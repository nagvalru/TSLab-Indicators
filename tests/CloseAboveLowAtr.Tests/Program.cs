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

// Use a decimal sum of pairwise distances, with explicit window bounds.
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
        decimal distances = 0, sum = 0, weights = 0;
        for (int j = first; j <= i; ++j)
        {
            distances += (decimal)bars[j].Close - (decimal)bars[j].Low;
            int w = j - first + 1;
            sum += tr[j] * w;
            weights += w;
        }
        prior = i <= p ? tr[..(i + 1)].Average() : prior + (tr[i] - prior) / p;
        decimal atr = weighted ? (i + 1 < p ? 0 : sum / weights) : prior;
        if (atr > 0) output[i] = (double)(100 * distances / (i + 1 - first) / atr);
    }
    return output;
}

void Matrix(IDataBar[] bars, bool exhaustive)
{
    feed.Bars = bars;
    foreach (bool w in new[] { false, true })
    for (int p = 5; p <= 100; ++p)
    {
        var block = new CloseAboveLowAtr { Period = p, WATR = w };
        var baseline = block.Execute(source);
        Compare(baseline, Reference(bars, p, w), $"Period {p} WATR {w}");
        if (p % 5 != 0 || !exhaustive && p != 10) continue;
        for (int smooth = 0; smooth <= 20; ++smooth)
        for (int phase = -100; phase <= 100; phase += 25)
        {
            block.smooth = smooth;
            block.smoothphase = phase;
            var expected = smooth < 2 ? baseline : new JMA { Length = smooth, Phase = phase }.Execute(baseline);
            Compare(block.Execute(source), expected, $"Period={p}, WATR={w}, smooth={smooth}, phase={phase}");
        }
    }
}

var defaults = new CloseAboveLowAtr();
Check(defaults is { Period: 10, WATR: false, smooth: 0, smoothphase: 0 }, "defaults");
var flat = Bar(100, 100, 100);
var spike = Bar(200, 100, 200);
var data = Enumerable.Repeat(flat, 100).Concat(Enumerable.Range(0, 685)
    .Select(i => Bar(105 + i % 17, 93 - i % 4, 101 + i % 5))).ToArray();
foreach (bool weighted in new[] { false, true })
foreach (int length in new[] { 0, 1, 2, 7, 20 })
{
    var block = new CloseAboveLowAtr { WATR = weighted, smooth = length, smoothphase = 25 };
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
feed.Bars = [spike, ..Enumerable.Repeat(Bar(200, 200, 200), 10)];
Compare(new CloseAboveLowAtr { WATR = true }.Execute(source),
    [0, 0, 0, 0, 0, 0, 0, 0, 0, 550, 0], "weighted first full window and no clipping");
Check(defaults.Execute(source)[0] == 100, "first high minus low");
feed.Bars = [Bar(1, 0, 1), Bar(10, 9, 10), Bar(0, -2, -1), spike, flat, flat, flat, flat, flat, flat, flat, flat, flat, flat, flat];
Matrix(feed.Bars, false);
foreach (bool w in new[] { false, true })
{
    var block = new CloseAboveLowAtr { WATR = w, Period = 5 };
    foreach (double high in new[] { 1e-120, 1e306, 1e308 })
    {
        feed.Bars = Enumerable.Repeat(Bar(high, 0, high), 50).ToArray();
        Compare(block.Execute(source).Skip(4).ToArray(), Enumerable.Repeat(100d, 46).ToArray(), "scale");
    }
}
foreach (var (p, n, ph) in new[] { (4,0,0), (101,0,0), (10,-1,0), (10,21,0), (10,0,-101), (10,7,101) })
{
    try
    {
        new CloseAboveLowAtr { Period = p, smooth = n, smoothphase = ph }.Execute(source);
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
    foreach (var (weighted, length, key) in new[] { (false,0,"Ordinary"), (true,0,"LinearW"), (false,7,"PhaseA"), (true,7,"PhaseB") })
    {
        var reference = root.GetProperty(key).EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var block = new CloseAboveLowAtr { WATR = weighted, smooth = length, smoothphase = 25 };
        Compare(block.Execute(source), reference, key);
    }
    Console.WriteLine($"Lab bars={feed.Bars.Length}, 192 raw series, 7560 grid combinations and four Lab baselines passed.");
}
Console.WriteLine($"CloseAboveLowAtr passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
