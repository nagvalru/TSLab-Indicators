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

static IDataBar Bar(double o, double c, double wick = 1) =>
    new DataBar(DateTime.UnixEpoch, o, Math.Max(o, c) + wick, Math.Min(o, c) - wick, c, 10, 0);

// Independent reference: pairwise distances, then a fresh sum per window.
static double[] Mean(IDataBar[] bars, int p)
{
    var mean = new double[bars.Length];
    var range = new double[bars.Length];
    int start = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        double o = bars[i].Open, c = bars[i].Close;
        if (!double.IsFinite(o) || !double.IsFinite(c))
        {
            start = i + 1;
            mean[i] = double.NaN;
            continue;
        }
        double prev = i == start ? o : bars[i - 1].Close;
        range[i] = Math.Max(Math.Abs(o - c), Math.Max(Math.Abs(o - prev), Math.Abs(c - prev)));
        int first = Math.Max(start, i - p + 1);
        mean[i] = range.AsSpan(first, i - first + 1).ToArray().Average();
    }
    return mean;
}

var block = new BodyATR();
Check(block.Period == 10 && block.Smooth == 0, "defaults");
Check(block.Execute(source).Count == 0, "empty");
feed.Bars = [Bar(100, 100, 10), Bar(115, 112), Bar(111, 114)];
Compare(block.Execute(source), [0, 7.5, 6], "first doji, gap up, prev close inside");
feed.Bars = [Bar(10,12), Bar(17,19), Bar(12,10), Bar(10,10), Bar(10,10), Bar(10,11), Bar(13,13)];
Compare(block.Execute(source), [2, 4.5, 6, 4.5, 3.6, 19.0/6, 3], "ADTEST");
block.Period = 5;
Compare(block.Execute(source), [2, 4.5, 6, 4.5, 3.6, 3.4, 2.4], "window slide");
foreach (int smooth in new[] { 0, 1, 7, 20 })
{
    block.Smooth = smooth;
    feed.Bars = Enumerable.Range(0, 350).Select(i => Bar(8, 8, i)).ToArray();
    Compare(block.Execute(source), new double[350], "flat with wicks");
}

var rng = new Random(133);
var series = Enumerable.Range(0, 685).Select(i =>
    Bar(100 + rng.Next(-30, 30) / 8.0, 100 + rng.Next(-30, 30) / 8.0, i % 17)).ToArray();
void Matrix(IDataBar[] bars)
{
    feed.Bars = bars;
    for (int period = 5; period <= 100; period += 5)
    {
        var baseline = Mean(bars, period);
        for (int s = 0; s <= 20; ++s)
        {
            var tested = new BodyATR { Period = period, Smooth = s };
            var expected = s == 0 ? baseline : new JMA { Length = s, Phase = 0 }.Execute(baseline);
            Compare(tested.Execute(source), expected, $"Period={period}, Smooth={s}");
        }
    }
}
Matrix(series);
var withBreak = (IDataBar[])series.Clone();
withBreak[98] = Bar(double.NaN, 110);
withBreak[207] = Bar(10, double.PositiveInfinity);
Matrix(withBreak);
foreach (int period in new[] { 5, 10, 37, 50, 100 })
foreach (int s in new[] { 0, 1, 7, 20 })
{
    block.Period = period;
    block.Smooth = s;
    feed.Bars = series;
    var all = block.Execute(source);
    foreach (int n in new[] { 1, 4, 5, 60, 67, 68, 80, 81, 99, 100, 101, 350, 684 })
    {
        feed.Bars = series[..n];
        Compare(block.Execute(source), all.Take(n).ToArray(), "append");
    }
    feed.Bars = series.Select(b => Bar(b.Open, b.Close, 12345)).ToArray();
    Compare(block.Execute(source), all, "wick independence");
}
foreach (var (p, s) in new[] { (4,0), (101,0), (10,-1), (10,21) })
{
    try
    {
        new BodyATR { Period = p, Smooth = s }.Execute(source);
        throw new Exception("Invalid parameter accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    var data = file.RootElement;
    feed.Bars = data.GetProperty("Src").EnumerateArray().Select(x =>
        Bar(x.GetProperty("open").GetDouble(), x.GetProperty("close").GetDouble())).ToArray();
    Matrix(feed.Bars);
    foreach (var (key, s) in new[] { ("RangeMean", 0), ("SmoothRange", 7) })
    {
        var reference = data.GetProperty(key).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        Compare(new BodyATR { Smooth = s }.Execute(source), reference, key);
    }
    Console.WriteLine($"Lab bars={feed.Bars.Length}, SMA and JMA baselines passed.");
}
Console.WriteLine($"BodyATR passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
