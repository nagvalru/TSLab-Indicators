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
IList<double> Run(IDataBar[] bars, int p = 5)
{
    feed.Bars = bars;
    return new IBS { Length = p }.Execute(source);
}

// Recompute every window from scratch, starting from the newest bar.
static double[] Expected(IDataBar[] bars, int n)
{
    var a = new double[bars.Length];
    for (int i = 0; i < a.Length; ++i)
    {
        double total = 0;
        int count = 0;
        for (int j = i; j >= 0 && count < n; --j)
        {
            var b = bars[j];
            if (b == null || !double.IsFinite(b.High) || !double.IsFinite(b.Low)
                || !double.IsFinite(b.Close) || !(b.Low <= b.Close && b.Close <= b.High)) break;
            total += b.High == b.Low ? 50 : 100 * (b.Close - b.Low) / (b.High - b.Low);
            count++;
        }
        a[i] = count == 0 ? double.NaN : total / count;
    }
    return a;
}
var top = Bar(10, 12, 8, 12);
var low = Bar(10, 12, 8, 8);
var mid = Bar(10, 12, 8, 10);
var flat = Bar(10, 10, 10, 10);
var narrow = Bar(10, 11, 10, 11);
var wide = Bar(10, 5000, 0, 0);
Check(new IBS().Length == 5, "default length");
try { new IBS().Execute(null!); throw new Exception("null input"); }
catch (ArgumentNullException) { ++checks; }
foreach (int p in new[] { -1, 0 })
{
    try { Run([top], p); throw new Exception("bad length"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Compare(Run([]), [], "empty");
Compare(Run([top, low, low, low, low, low]), [100, 50, 100.0/3, 25, 20, 0], "first bar");
Compare(Run([flat, top, top, low, low, top]), [50, 75, 250.0/3, 62.5, 50, 60], "flat start");
Compare(Run([narrow, wide], 2), [100, 50], "equal weight");
Compare(Run([top, low, flat, mid, Bar(-4, -2, -6, -5)], 1), [100, 0, 50, 50, 25], "raw");
Compare(Run([mid, mid, mid, flat, mid, mid, mid, mid]), Enumerable.Repeat(50d, 8).ToArray(), "flat among midpoints");
Compare(Run([Bar(0, double.MaxValue, -double.MaxValue, 0)], 1), [50], "extreme range");
Compare(Run([Bar(0, double.Epsilon, 0, double.Epsilon)], 1), [100], "tiny range");
foreach (var invalid in new[] { null, Bar(0, double.NaN, 0, 0), Bar(0, 2, double.NegativeInfinity, 0),
    Bar(0, 2, 0, double.NaN), Bar(0, 0, 1, 0), Bar(0, 2, 1, 3), Bar(0, 1, 1, 0) })
    Compare(Run([top, mid, invalid!, low, flat, top], 2), [100, 75, double.NaN, 0, 25, 75], "reset");

int[] periods = [.. Enumerable.Range(1, 100), 101, 200, 400, 685, 686, int.MaxValue];
void Matrix(IDataBar[] sample)
{
    foreach (int p in periods)
    {
        var result = Run(sample, p);
        Compare(result, Expected(sample, p), $"period {p}");
        Check(result.All(x => double.IsNaN(x) || x >= 0 && x <= 100), "bounds");
    }
}
var data = Enumerable.Range(0, 685).Select(i => i switch
{
    165 => flat, 244 => null!, 286 => Bar(0, double.NaN, 98, 0),
    160 or 320 => wide, _ => Bar(100, 101 + i % 7, 99 - i % 5, 100)
}).ToArray();
Matrix(data);
Matrix(Enumerable.Repeat(flat, 200).ToArray());
foreach (int p in new[] { 1, 5, 50, 200, int.MaxValue })
{
    var full = Run(data, p);
    for (int len = 0; len < data.Length; ++len)
        Compare(Run(data[..len], p), full.Take(len).ToArray(), "closed bars");
}
var longRun = Enumerable.Range(0, 250000).Select(i => i % 2 == 0 ? narrow : wide).ToArray();
Check(Run(longRun, 100).Skip(99).All(x => x == 50), "long history");
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = file.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        Bar(b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Matrix(actual);
    foreach (int n in new[] { 1, 3, 5, 10, 50, 100, 200 })
        Compare(Run(actual, n), file.RootElement.GetProperty("Mean" + n).EnumerateArray()
            .Select(v => v.GetDouble()).ToArray(), "Lab formula + SMA");
    Console.WriteLine($"Lab bars={actual.Length}, {periods.Length} periods.");
}
Console.WriteLine($"IBS passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
