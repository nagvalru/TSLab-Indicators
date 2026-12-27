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

// Use decimal arithmetic, pairwise distances and explicit window bounds.
// The old ATR uses an extra warm-up sample before the Wilder recurrence.
static double[] Reference(IDataBar[] bars, int p, bool weighted)
{
    var tr = new decimal[bars.Length];
    var output = new double[bars.Length];
    decimal prior = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = bars[i];
        decimal hi = (decimal)b.High, lo = (decimal)b.Low;
        decimal prev = i == 0 ? lo : (decimal)bars[i - 1].Close;
        tr[i] = Math.Max(hi - lo, Math.Max(Math.Abs(hi - prev), Math.Abs(lo - prev)));
        int first = Math.Max(0, i - p + 1);
        decimal sum = 0, weights = 0;
        for (int j = first; j <= i; ++j)
        {
            int w = j - first + 1;
            sum += tr[j] * w;
            weights += w;
        }
        prior = i <= p ? tr[..(i + 1)].Average() : prior + (tr[i] - prior) / p;
        decimal atr = weighted ? (i + 1 < p ? 0 : sum / weights) : prior;
        output[i] = (double)atr;
    }
    return output;
}

static double[] Percent(IDataBar[] bars, IList<double> ranges)
{
    var output = new double[bars.Length];
    for (int i = 0; i < bars.Length; ++i)
    {
        double sum = bars[i].High + bars[i].Low;
        output[i] = sum == 0 ? double.NaN : 200 * ranges[i] / sum;
    }
    return output;
}

void Matrix(IDataBar[] bars, bool exhaustive)
{
    feed.Bars = bars;
    foreach (bool w in new[] { false, true })
    for (int p = 5; p <= 100; ++p)
    {
        var block = new AtrPercent { Period = p, WATR = w };
        var atr = Reference(bars, p, w);
        Compare(block.Execute(source), Percent(bars, atr), $"Period {p} WATR {w}");
        if (p % 5 != 0 || !exhaustive && p != 10) continue;
        for (int n = 0; n <= 20; ++n)
        {
            block.Smooth = n;
            var expected = n == 0 ? atr : new JMA { Length = n, Phase = 0 }.Execute(atr);
            Compare(block.Execute(source), Percent(bars, expected), $"Period={p}, WATR={w}, Smooth={n}");
        }
    }
}

var defaults = new AtrPercent();
Check(defaults is { Period: 10, WATR: false, Smooth: 0 }, "defaults");
var flat = Bar(100, 100, 100);
var spike = Bar(200, 100, 200);
var data = Enumerable.Repeat(flat, 100).Concat(Enumerable.Range(0, 685)
    .Select(i => Bar(105 + i % 17, 93 - i % 4, 101 + i % 5))).ToArray();
foreach (bool weighted in new[] { false, true })
foreach (int length in new[] { 0, 1, 2, 7, 20 })
{
    var block = new AtrPercent { WATR = weighted, Smooth = length };
    feed.Bars = data;
    var full = block.Execute(source);
    Check(full.Take(100).All(x => x == 0) && full.All(double.IsFinite) && full[^1] > 0, "flat to moving");
    foreach (int n in new[] { 0, 1, 4, 9, 10, 11, 12, 67, 68, 80, 81, 100, 101, 173, 784 })
    {
        feed.Bars = data[..n];
        Compare(block.Execute(source), full.Take(n).ToArray(), $"prefix {n}");
    }
    feed.Bars = [..data, Bar(double.NaN), ..data];
    Compare(block.Execute(source), [..full, double.NaN, ..full], "missing data reset");
    feed.Bars = Enumerable.Repeat(flat, 200).ToArray();
    Compare(block.Execute(source), new double[200], "flat");
}
// The legacy multiplier produced 20 per mille for this 2% range.
feed.Bars = Enumerable.Repeat(Bar(101, 99, 100), 200).ToArray();
Compare(defaults.Execute(source), Enumerable.Repeat(2d, 200).ToArray(), "percent scale");
feed.Bars = [Bar(101, 99, 101), Bar(101, 99, 99)];
Compare(defaults.Execute(source), [2, 2], "midpoint, not close");
feed.Bars = [spike, ..Enumerable.Repeat(Bar(200, 200, 200), 10)];
Compare(new AtrPercent { WATR = true }.Execute(source),
    [0, 0, 0, 0, 0, 0, 0, 0, 0, 50d / 55, 0], "first full weighted window");
Check(Math.Abs(defaults.Execute(source)[0] - 200d / 3) < 1e-12, "first high minus low");
feed.Bars = [Bar(1, 0, 1), Bar(10, 9, 10), Bar(0, -2, -1), spike, flat, flat, flat, flat, flat, flat, flat, flat, flat, flat, flat];
Matrix(feed.Bars, false);
Matrix([..data[..166], Bar(1,-1,0), Bar(0,0,0), ..data[166..238]], false);
feed.Bars = [Bar(1, -1, 0), Bar(2, 2, 2)];
Compare(defaults.Execute(source), [double.NaN, 100], "only zero midpoint is undefined");
foreach (bool w in new[] { false, true })
{
    var block = new AtrPercent { WATR = w, Period = 5 };
    foreach (double high in new[] { 1e-120, 1e306, 1e308 })
    {
        feed.Bars = Enumerable.Repeat(Bar(high, 0, high), 50).ToArray();
        Compare(block.Execute(source).Skip(4).ToArray(), Enumerable.Repeat(200d, 46).ToArray(), "scale");
    }
}
feed.Bars = [Bar(1.6e308, 1.4e308, 1.5e308)];
Compare(defaults.Execute(source), [40d / 3], "finite midpoint despite overflow of sum");
foreach (var (p, n) in new[] { (4,0), (101,0), (10,-1), (10,21) })
{
    try
    {
        new AtrPercent { Period = p, Smooth = n }.Execute(source);
        throw new Exception("Invalid parameter accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Matrix(data, false);
foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    var root = file.RootElement;
    feed.Bars = root.GetProperty("Src").EnumerateArray().Select(x =>
        Bar(x.GetProperty("high").GetDouble(), x.GetProperty("low").GetDouble(), x.GetProperty("close").GetDouble())).ToArray();
    Matrix(feed.Bars, true);
    foreach (var (weighted, length, key) in new[] { (false,0,"PctA"), (true,0,"PctB"), (false,7,"SmoothA"), (true,7,"SmoothB") })
    {
        var reference = root.GetProperty(key).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var block = new AtrPercent { WATR = weighted, Smooth = length };
        Compare(block.Execute(source), reference, key);
    }
    Console.WriteLine($"Lab bars={feed.Bars.Length}, 192 raw series, 840 grid combinations and four Lab baselines passed.");
}
Console.WriteLine($"AtrPercent passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
