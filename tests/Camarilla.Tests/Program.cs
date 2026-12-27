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

static IDataBar Bar(int day, double high, double low, double close, int month = 1, int hour = 0) =>
    new DataBar(new DateTime(2026, month, day, hour, 0, 0), close, high, low, close, 10, 0);

// Independent reference: group by date, compute the complete daily set
// in decimal arithmetic, then shift the whole set to the next date.
static double[] Reference(IDataBar[] bars, int level, decimal factor)
{
    var expected = new List<double>();
    double previous = double.NaN;
    foreach (var day in bars.GroupBy(b => b.Date.Date))
    {
        expected.AddRange(Enumerable.Repeat(previous, day.Count()));
        decimal h = (decimal)day.Max(b => b.High), l = (decimal)day.Min(b => b.Low);
        decimal c = (decimal)day.Last().Close;
        decimal a = (h - l) * 11 / 120;
        decimal? outer = l == 0 ? null : c * (h - l) / l;
        decimal? extra = factor == 0 ? 6 * a : (1 - factor) * 6 * a + factor * outer;
        decimal?[] levels =
        [
            (c + h + l) / 3, c - a, c - 2*a, c - 3*a, c - 6*a, c - outer,
            c + a, c + 2*a, c + 3*a, c + 6*a, c + outer, c + extra, c - extra
        ];
        previous = levels[level] is decimal price ? (double)price : double.NaN;
    }
    return expected.ToArray();
}

void Matrix(IDataBar[] bars, bool prefixes = false)
{
    var block = new Camarilla();
    for (int level = 0; level <= 12; ++level)
    for (int step = 0; step <= 10; ++step)
    {
        feed.Bars = bars;
        block.Output = level;
        block.G_coef = step / 10.0;
        var got = block.Execute(source);
        Compare(got, Reference(bars, level, step / 10m), $"Level {level}, G={step}/10");
        if (!prefixes) continue;
        for (int n = 0; n <= bars.Length; ++n)
        {
            feed.Bars = bars[..n];
            Check(block.Execute(source).SequenceEqual(got.Take(n)), $"Prefix {n}");
        }
    }
}

var test = new Camarilla();
Check(test.Output == 0 && test.G_coef == 0.2, "Defaults");
Matrix([]);
Matrix([Bar(1, 200, 190, 197)]);
Matrix([Bar(1, 102, 99, 101), Bar(1, 130, 77, 116, hour: 21)]);
Matrix(Enumerable.Range(1, 22).Select(i => Bar(i, 100, 100, 100)).ToArray());
Matrix([Bar(1, 110, 0, 100), Bar(2, 70, 0, 0), Bar(3, 10, -5, 1), Bar(4, 12, 4, 6)], true);
Matrix([Bar(1, 120, 99, 112), Bar(1, 145, 90, 130, hour: 3), Bar(1, 135, 95, 98, hour: 20),
    Bar(4, 40, 30, 35), Bar(4, 42, 17, 18, hour: 1), Bar(5, 125, 121, 122),
    Bar(5, 150, 100, 133, hour: 23), Bar(6, 100, 96, 97)], true);
// Equal day numbers in consecutive months are three different dates.
feed.Bars = [Bar(10, 110, 90, 100), Bar(10, 120, 105, 107, 2), Bar(10, 121, 90, 110, 3)];
Compare(new Camarilla { Output = 8 }.Execute(source), [double.NaN, 105.5, 111.125], "Month change");
Matrix(feed.Bars);
feed.Bars = [Bar(1, 60999, 49000, 54000), Bar(2, 80000, 100, 500)];
Compare(new Camarilla { Output = 6 }.Execute(source), [double.NaN, 54000 + 11999 * 1.1 / 12], "Unrounded H1");
Matrix(feed.Bars);
foreach (var invalid in new Camarilla[] { new() { Output = -1 }, new() { Output = 13 },
    new() { G_coef = -0.1 }, new() { G_coef = 1.1 }, new() { G_coef = double.NaN },
    new() { G_coef = double.PositiveInfinity } })
{
    try { invalid.Execute(source); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var sample = data.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTimeOffset.FromUnixTimeSeconds(b.GetProperty("time").GetInt64()).UtcDateTime,
            b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(sample);
    Console.WriteLine($"Lab bars={sample.Length}, 13 levels × 11 factors.");
}
Console.WriteLine($"Camarilla passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
