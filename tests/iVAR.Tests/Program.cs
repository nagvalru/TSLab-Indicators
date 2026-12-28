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

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(DateTime.Today, o, h, l, c, 10, 0);
IList<double> Run(IDataBar[] bars, int n = 5, int m = 3)
{
    feed.Bars = bars;
    return new iVAR { Length = n, Smooth = m }.Execute(source);
}

// Direct, non-overlapping segments and uncentered least squares.
static double Index(IDataBar[] bars, int end, int n)
{
    int w = 1 << n;
    if (end + 1 < w) return double.NaN;
    double sx = 0, sy = 0, sxx = 0, sxy = 0;
    for (int size = 1; size <= w; size *= 2)
    {
        double sum = 0;
        for (int first = end + 1 - w; first <= end; first += size)
        {
            double hi = double.NegativeInfinity, lo = double.PositiveInfinity;
            for (int i = first; i < first + size; ++i)
            {
                var bar = bars[i];
                if (bar == null || !double.IsFinite(bar.High) || !double.IsFinite(bar.Low)
                    || bar.High < bar.Low) return double.NaN;
                hi = Math.Max(hi, bar.High);
                lo = Math.Min(lo, bar.Low);
            }
            sum += hi - lo;
        }
        if (sum == 0) return double.NaN;
        double x = Math.Log(size), y = Math.Log(sum);
        sx += x;
        sy += y;
        sxx += x * x;
        sxy += x * y;
    }
    return (sx * sy - (n + 1) * sxy) / ((n + 1) * sxx - sx * sx);
}

var fixedBar = Bar(10, 11, 9, 10);
var flat = Bar(10, 10, 10, 10);
Check(new iVAR() is { Length: 5, Smooth: 3 }, "defaults");
try { new iVAR().Execute(null!); throw new Exception("null input"); }
catch (ArgumentNullException) { ++checks; }
foreach (var (n, m) in new[] { (0, 0), (21, 1), (-1, 0), (2, 16), (5, -1) })
{
    try { Run([flat], n, m); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Compare(Run([]), [], "empty");
Compare(Run([fixedBar, flat]), [double.NaN, double.NaN], "short history");
Compare(Run([flat, flat, fixedBar, fixedBar], 1, 0), [double.NaN, double.NaN, 0, 1], "flat recovery");
Compare(Run([Bar(0, 1, 0, 1), Bar(3, 4, 3, 4)], 1, 0), [double.NaN, -1], "price gap");
foreach (var invalid in new[] { null, Bar(0, double.NaN, 0, 0), Bar(0, 2, double.NegativeInfinity, 0),
    Bar(0, 0, 1, 0), Bar(0, double.PositiveInfinity, 0, 0) })
    Compare(Run([fixedBar, fixedBar, invalid!, fixedBar, fixedBar], 1),
        [double.NaN, 1, double.NaN, double.NaN, 1], "invalid leaves window");
foreach (var b in new[] { fixedBar, Bar(0, double.MaxValue, -double.MaxValue, 0), Bar(0, double.Epsilon, 0, 0) })
    Compare(Run(Enumerable.Repeat(b, 132).ToArray(), 7, 0).Skip(127).ToArray(), [1, 1, 1, 1, 1], "equal ranges");
var trend = Enumerable.Range(-160, 320).Select(i => Bar(i, i + 1, i, i + 1)).ToArray();
foreach (int n in Enumerable.Range(1, 8))
{
    var a = Run(trend, n, 0);
    Check(a.Take((1 << n) - 1).All(double.IsNaN), "warmup");
    Check(a.Skip((1 << n) - 1).All(x => x == 0), "touching ranges");
}
void Matrix(IDataBar[] sample)
{
    foreach (int n in Enumerable.Range(1, 20))
    {
        var direct = Enumerable.Range(0, sample.Length).Select(i => Index(sample, i, n)).ToArray();
        var raw = Run(sample, n, 0);
        Compare(raw, direct, $"raw, n={n}");
        foreach (int m in Enumerable.Range(1, 15))
        {
            var smoothed = new JMA { Length = m, Phase = 0 }.Execute(raw);
            Compare(Run(sample, n, m), smoothed, $"JMA n={n}, m={m}");
        }
    }
}
var data = Enumerable.Range(0, 685).Select(i => i switch
{
    165 => flat, 244 => null!, 286 => Bar(0, double.NaN, 98, 0),
    >= 410 and <= 486 => flat, _ => Bar(100, 101 + i % 7, 99 - i % 5, 100)
}).ToArray();
Matrix(data);
Matrix(Enumerable.Repeat(flat, 200).ToArray());
foreach (var (n, m) in new[] { (1, 0), (5, 3), (6, 15), (7, 0), (10, 3) })
{
    var full = Run(data, n, m);
    for (int len = 0; len < data.Length; ++len)
        Compare(Run(data[..len], n, m), full.Take(len).ToArray(), "closed bars");
}
var longRun = Run(Enumerable.Repeat(fixedBar, (1 << 20) + 1).ToArray(), 20);
Check(longRun.Take((1 << 20) - 1).All(double.IsNaN) && longRun[^2] == 1 && longRun[^1] == 1, "largest window");
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = file.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        Bar(b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 20 exponents, 16 smoothing settings.");
}
Console.WriteLine($"iVAR passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
