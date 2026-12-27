using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, TestSecurity>();
var feed = (TestSecurity)(object)source;
int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
void Compare(IList<double> got, IList<double> expected, string label)
{
    Check(got.Count == expected.Count, label);
    for (int i = 0; i < got.Count; ++i)
    {
        double a = got[i], b = expected[i];
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-8))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double h, double l, double c) =>
    new DataBar(DateTime.UnixEpoch, c, h, l, c, 10, 0);

// Independent series calculations. Pairwise distances give the population variance
// without subtracting two large raw moments or duplicating the handler's ring buffer.
static double[] Expected(IDataBar[] bars, int p, int n, int mode)
{
    var result = new double[bars.Length];
    int start = 0;
    double strength = 0, plus = 0, minus = 0;
    double Blend(double last, double sample) => ((p - 1) * last + 2 * sample) / (p + 1);
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = bars[i];
        if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) || !double.IsFinite(b.Close))
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        if (i == start) strength = plus = minus = 0;
        else
        {
            double up = Math.Max(0, b.High - bars[i - 1].High);
            double down = Math.Max(0, bars[i - 1].Low - b.Low);
            plus = Blend(plus, up > down ? up : 0);
            minus = Blend(minus, down > up ? down : 0);
            // Common smoothed true range cancels out of the directional ratio.
            double total = plus + minus;
            strength = Blend(strength, total == 0 ? 0 : 100 * Math.Abs(plus - minus) / total);
        }
        result[i] = double.NaN;
        if (i - start + 1 < n) continue;
        double distances = 0;
        for (int j = i - n + 1; j <= i; ++j)
        for (int k = j + 1; k <= i; ++k)
        {
            double d = bars[k].Close - bars[j].Close;
            distances += d * d;
        }
        double signed = (plus < minus ? -1 : 1) * 4 * strength * Math.Sqrt(distances) / n;
        result[i] = mode == 0 ? signed : Math.Max(0, mode == 1 ? signed : -signed);
    }
    return result;
}

var block = new AdxBandWidth();
Check(block.ADXperiod == 14 && block.BandsPeriod == 20 && block.Output == 0, "defaults");
Check(block.Execute(source).Count == 0, "empty");
feed.Bars = Enumerable.Repeat(Bar(100, 100, 100), 75).ToArray();
var flat = block.Execute(source);
Check(flat.Take(19).All(double.IsNaN) && flat.Skip(19).All(x => x == 0), "flat and warm-up");
feed.Bars = [.. feed.Bars[..18], Bar(108, 100, 108), Bar(108, 93, 93)];
block.ADXperiod = 15; // Last two smoothed directional movements both equal 7/8.
double tie = block.Execute(source)[19];
Check(tie > 0, "equal DI with positive ADX");
block.Output = 1;
Check(block.Execute(source)[19] == tie, "tie goes to positive side");
block.Output = 2;
Check(block.Execute(source)[19] == 0, "tie excluded from negative side");

void Matrix(IDataBar[] bars)
{
    feed.Bars = bars;
    for (int p = 10; p <= 20; ++p)
    for (int n = 10; n <= 20; ++n)
    for (int mode = 0; mode < 3; ++mode)
    {
        var tested = new AdxBandWidth { ADXperiod = p, BandsPeriod = n, Output = mode };
        var actual = tested.Execute(source);
        Compare(actual, Expected(bars, p, n, mode), $"ADX={p} Bands={n} Output={mode}");
        foreach (int length in new[] { 1, n - 1, n, n + 1, bars.Length - 1 })
        {
            feed.Bars = bars[..length];
            Compare(tested.Execute(source), actual.Take(length).ToArray(), "append");
        }
        feed.Bars = bars;
    }
}
var rng = new Random(134);
var series = Enumerable.Range(0, 685).Select(i =>
{
    double c = 100 + rng.NextDouble() * 40;
    return Bar(c + rng.NextDouble(), c - rng.NextDouble(), c);
}).ToArray();
Matrix(series);
series[0] = Bar(10, 5, double.NaN);
series[100] = Bar(double.NaN, 5, 6);
series[101] = Bar(10, double.NegativeInfinity, 8);
series[319] = Bar(20, 10, double.PositiveInfinity);
Matrix(series);
Matrix(Enumerable.Range(0, 130).Select(i =>
{
    double v = 1e12 + i / 1024.0;
    return Bar(v, v, v);
}).ToArray());
foreach (var (p, n, m) in new[] { (9,10,0), (21,10,0), (10,9,0), (10,21,0), (10,10,-1), (10,10,3) })
{
    try
    {
        new AdxBandWidth { ADXperiod = p, BandsPeriod = n, Output = m }.Execute(source);
        throw new Exception("Invalid parameter accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    var data = file.RootElement;
    feed.Bars = data.GetProperty("Src").EnumerateArray().Select(x =>
        Bar(x.GetProperty("high").GetDouble(), x.GetProperty("low").GetDouble(), x.GetProperty("close").GetDouble())).ToArray();
    Matrix(feed.Bars);
    double At(string key, int i) => data.GetProperty(key)[i].GetDouble();
    var stock = Enumerable.Range(0, feed.Bars.Length).Select(i => i < 19 ? double.NaN :
        (At("Up", i) >= At("Down", i) ? 1 : -1) * At("Strength", i) *
        (At("Upper", i) - At("Lower", i)) * Math.Sqrt(19.0 / 20)).ToArray();
    Compare(new AdxBandWidth().Execute(source), stock, "Lab ADXFull, DIP, DIM, corrected band width");
    Console.WriteLine($"Lab bars={feed.Bars.Length}, all settings and built-in references passed.");
}
Console.WriteLine($"AdxBandWidth passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
