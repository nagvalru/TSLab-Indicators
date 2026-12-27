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

static IDataBar Bar(double h, double l = 0, double c = 0) =>
    new DataBar(DateTime.UnixEpoch, c, h, l, c, 10, 0);

// Independent calculation: explicit pairwise distances and a running minimum
// and maximum for every possible lookback ending at the same bar.
void Matrix(IDataBar[] bars, bool exhaustive)
{
    feed.Bars = bars;
    var tr = new double[bars.Length];
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        double prev = i == 0 ? b.Low : bars[i - 1].Close;
        tr[i] = Math.Max(b.High - b.Low, Math.Max(Math.Abs(b.High - prev), Math.Abs(b.Low - prev)));
    }
    foreach (int p in Enumerable.Range(1, 100))
    {
        var means = new double[bars.Length];
        for (int i = 0; i < bars.Length; i++)
            means[i] = tr[Math.Max(0, i - p + 1)..(i + 1)].Average();
        var lo = means.ToArray();
        var hi = means.ToArray();
        var expected = new double[means.Length];
        for (int n = 0; n <= 100; ++n)
        {
            for (int i = n - 1; n > 0 && i < bars.Length; i++)
            {
                lo[i] = Math.Min(lo[i], means[i + 1 - n]);
                hi[i] = Math.Max(hi[i], means[i + 1 - n]);
                expected[i] = hi[i] == lo[i] ? 0 : (means[i] - lo[i]) * 100 / (hi[i] - lo[i]);
            }
            if (!exhaustive && n % 5 != 0 && n != 1) continue;
            var block = new AtrRangePosition { AtrPeriod = p, NormPeriod = n };
            var series = block.Execute(source);
            Compare(series, expected, $"ATR {p} window {n}");
            if (n == 100)
            {
                foreach (int length in new[] { 1, p, p + 99, bars.Length - 1 })
                {
                    feed.Bars = bars[..length];
                    Check(series.Take(length).SequenceEqual(block.Execute(source)), "closed bars changed");
                }
                feed.Bars = bars;
            }
        }
    }
}

var indicator = new AtrRangePosition();
Check(indicator.AtrPeriod == 5 && indicator.NormPeriod == 100, "defaults");
Check(indicator.Execute(source).Count == 0, "empty");
feed.Bars = [Bar(2), Bar(1), Bar(3)];
Compare(indicator.Execute(source), [0, 0, 100], "short history");
indicator.AtrPeriod = 1;
indicator.NormPeriod = 5;
feed.Bars = [Bar(110, 90, 100), Bar(125, 120, 122), Bar(120, 110, 112)];
Compare(indicator.Execute(source), [0, 100, 0], "gap up and gap down");
foreach (double scale in new[] { 1e-100, 1e-10, 1.0, 1e6, 1e290, 1e307 })
{
    feed.Bars = new[] { 1, 2, 3, 4, 5, 6, 2 }.Select(x => Bar(x * scale)).ToArray();
    Compare(indicator.Execute(source), [0, 100, 100, 100, 100, 100, 0], "no fixed bounds");
}
foreach (double level in new[] { 0, 1e-11, 0.1, 7, 2e6, double.MaxValue })
{
    feed.Bars = Enumerable.Repeat(Bar(level), 230).ToArray();
    Compare(new AtrRangePosition { AtrPeriod = 100 }.Execute(source), new double[230], "flat");
}
feed.Bars = [Bar(1), Bar(2), Bar(5), Bar(double.NaN), Bar(7), Bar(3), Bar(9), Bar(6)];
Compare(indicator.Execute(source), [0, 100, 100, double.NaN, 0, 0, 100, 50], "restart after missing bar");
feed.Bars = [Bar(1), Bar(2), Bar(5), Bar(3)];
foreach (int n in new[] { 0, 1 })
    Compare(new AtrRangePosition { NormPeriod = n }.Execute(source), [0, 0, 0, 0], "zero range");
feed.Bars = [Bar(1), Bar(1), Bar(1), Bar(Math.BitIncrement(1)), Bar(1), Bar(1), Bar(1)];
Compare(new AtrRangePosition { AtrPeriod = 3 }.Execute(source), [0, 0, 0, 100, 100, 100, 0], "one ulp");
feed.Bars = [Bar(1e80), Bar(7), Bar(7), Bar(7), Bar(7), Bar(7), Bar(7), Bar(8)];
Compare(new AtrRangePosition { AtrPeriod = 2, NormPeriod = 3 }.Execute(source),
    [0, 0, 0, 0, 0, 0, 0, 100], "outlier left");
foreach (var (p, n) in new[] { (0, 1), (101, 100), (1, -1), (5, 101) })
{
    try
    {
        new AtrRangePosition { AtrPeriod = p, NormPeriod = n }.Execute(source);
        throw new Exception("Invalid period accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
var random = new Random(136);
Matrix(Enumerable.Range(0, 250).Select(i => Bar(random.Next(1, 100) / 8.0)).ToArray(), false);
foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    var data = file.RootElement;
    feed.Bars = data.GetProperty("Src").EnumerateArray().Select(x =>
        Bar(x.GetProperty("high").GetDouble(), x.GetProperty("low").GetDouble(), x.GetProperty("close").GetDouble())).ToArray();
    Matrix(feed.Bars, true);
    foreach (var (p, n, key) in new[] { (5, 100, "Pos100"), (5, 5, "Pos5"), (100, 5, "PosLong") })
    {
        var reference = data.GetProperty(key).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        Compare(new AtrRangePosition { AtrPeriod = p, NormPeriod = n }.Execute(source), reference, key);
    }
    Console.WriteLine($"Lab bars={feed.Bars.Length}, 10100 combinations and three built-in baselines passed.");
}
Console.WriteLine($"AtrRangePosition passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
