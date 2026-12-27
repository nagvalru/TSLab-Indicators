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
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-10))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double close, double width = 0) =>
    new DataBar(DateTime.Today, close, close + width, close - width, close, 10, 0);

// Independent window scans, explicit weights, regression fitted by least squares.
// No production moving average or rolling high/low implementation is used here.
static double[] Reference(IDataBar[] bars, int n, int m, int method)
{
    var output = Enumerable.Repeat(double.NaN, bars.Length).ToArray();
    var x = new List<double>();
    int since = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) || !double.IsFinite(b.Close)
            || b.Close < b.Low || b.Close > b.High)
        {
            since = i + 1;
            x.Clear();
            continue;
        }
        if (i - since < n) continue;
        double a = bars[i - n].Close, h = a, l = a;
        for (int j = i; j > i - n; --j)
        {
            h = Math.Max(h, bars[j].High);
            l = Math.Min(l, bars[j].Low);
        }
        x.Add(h == l ? 0 : Math.Abs(b.Close - a) * 100 / (h - l));
        int k = x.Count - 1;
        double Value(int age) => x[Math.Max(0, k - age)];
        double Previous(int age) => age > k ? x[0] : output[i - age];
        double Wma(int age, int len)
        {
            double total = 0;
            for (int t = 0; t < len; ++t) total += (len - t) * Value(age + t);
            return 2 * total / (len * (len + 1));
        }
        int count = Math.Min(m, k + 1);
        double total = 0, slope = 0, weights = 0;
        switch (method)
        {
            case 0:
            case 2:
                for (int j = 0; j < count; ++j) total += Value(j);
                output[i] = method == 0 || k < m ? total / count : ((m - 1) * Previous(1) + x[k]) / m;
                break;
            case 1:
            case 7:
                double price = method == 1 ? x[k] : 2 * x[k] - Value((m - 1) / 2);
                output[i] = (2 * price + (m - 1) * Previous(1)) / (m + 1);
                break;
            case 3: output[i] = Wma(0, m); break;
            case 4:
                double center = (m - 1) / 2.0;
                for (int j = 0; j < m; ++j)
                {
                    total += Value(j);
                    slope += (center - j) * Value(j);
                    weights += (center - j) * (center - j);
                }
                output[i] = total / m + center * slope / weights;
                break;
            case 5:
                double alpha = 2.0 / (m + 1);
                output[i] = (alpha * x[k] + (3 - alpha) * Previous(1) - Previous(2)) / 2;
                break;
            case 6:
                if (count < m) { output[i] = x[k]; break; }
                for (int j = 0; j < m; ++j)
                {
                    double w = Math.Sin(Math.PI * (j + 1) / (m + 1));
                    total += w * Value(j);
                    weights += w;
                }
                output[i] = total / weights;
                break;
            case 8:
                int width = Convert.ToInt32(Math.Sqrt(m));
                for (int j = 0; j < width; ++j)
                    total += (width - j) * (2 * Wma(j, Convert.ToInt32(m / 2.0)) - Wma(j, m));
                output[i] = 2 * total / (width * (width + 1));
                break;
        }
    }
    return output;
}

void Matrix(IDataBar[] data)
{
    feed.Bars = data;
    for (int n = 30; n <= 90; n += 5)
    for (int m = 3; m <= 15; ++m)
    for (int mode = 0; mode <= 8; ++mode)
    {
        var block = new ChoppyMarketIndex { Period = n, MaPeriod = m, mamethod = mode };
        Compare(block.Execute(source), Reference(data,n,m,mode), $"{n}/{m}/{mode}");
    }
}
var block = new ChoppyMarketIndex();
Check(block.Period == 60 && block.MaPeriod == 10 && block.mamethod == 0, "Defaults");
Check(block.Execute(source).Count == 0, "Empty");
feed.Bars = Enumerable.Repeat(Bar(1), 60).ToArray();
Check(block.Execute(source).All(double.IsNaN), "No previous close");
feed.Bars = Enumerable.Repeat(Bar(1), 200).ToArray();
for (int i = 0; i < 9; i++)
    Check(new ChoppyMarketIndex { mamethod = i }.Execute(source).Skip(60).All(z => z == 0), "Flat");
foreach (int sign in new[] { -1, 1 })
{
    feed.Bars = Enumerable.Range(0, 200).Select(i => i < 130 ? Bar(10 * sign, 1) :
        (IDataBar)new DataBar(DateTime.Today, 20 * sign, sign > 0 ? 21 : -20, sign > 0 ? 20 : -21, 21 * sign, 1, 0)).ToArray();
    var gap = block.Execute(source);
    Check(Math.Abs(gap[189] - (9 * 1100.0 / 12 + 100) / 10) < 1e-10 && Math.Abs(gap[199]) < 1e-10, "Gap");
    feed.Bars = [Bar(-sign * double.MaxValue), ..Enumerable.Repeat(Bar(sign * double.MaxValue), 60)];
    Check(block.Execute(source)[60] == 100, "Wide range");
}
var rnd = new Random(146);
var sample = Enumerable.Range(0, 540).Select(i => Bar(rnd.Next(-120, 120), rnd.Next(0, 10))).ToArray();
sample[171] = Bar(double.NaN);
sample[392] = Bar(double.PositiveInfinity);
sample[393] = Bar(10, -1);
Matrix(sample);
for (int method = 0; method <= 8; method++)
{
    block.mamethod = method;
    feed.Bars = sample;
    var all = block.Execute(source);
    foreach (int k in new[] { 1, 60, 61, 62, 69, 70, 71, 171, 172, 232, 233, 320, 539 })
    {
        feed.Bars = sample[..k];
        Compare(block.Execute(source), all.Take(k).ToArray(), "Prefix");
    }
}
foreach (var invalid in new ChoppyMarketIndex[] { new() { Period=29 }, new() { Period=91 },
    new() { MaPeriod=2 }, new() { MaPeriod=16 }, new() { mamethod=-1 }, new() { mamethod=9 } })
{
    try { invalid.Execute(source); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = data.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTimeOffset.FromUnixTimeSeconds(b.GetProperty("time").GetInt64()).UtcDateTime,
            b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 13 CMI periods × 13 smoothing periods × 9 methods.");
}
Console.WriteLine($"ChoppyMarketIndex passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
