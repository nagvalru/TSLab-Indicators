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
IList<double> Run(IDataBar[] bars, int p = 14, int smoothing = 0)
{
    feed.Bars = bars;
    return new HLVolty { Period = p, Smooth = smoothing }.Execute(source);
}

// Calculate the unscaled EMA in price units. The optional second stage is
// the same separately tested JMA that users can connect after the percentage.
static double[] Expected(IDataBar[] bars, int n, int smoothing)
{
    var values = new double[bars.Length];
    double? mean = null;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = bars[i];
        if (b == null || !double.IsFinite(b.High - b.Low) || b.Low > b.High)
        {
            values[i] = double.NaN;
            mean = null;
            continue;
        }
        double width = b.High - b.Low;
        mean = !mean.HasValue || n == 1 ? width : mean.Value + 2.0 / (n + 1.0) * (width - mean.Value);
        double mid = (b.High + b.Low) / 2;
        values[i] = mid == 0 ? double.NaN : 100 * (mean.Value / mid);
    }
    return smoothing == 0 ? values : new JMA { Length = smoothing, Phase = 100 }.Execute(values).ToArray();
}

Check(new HLVolty().Period == 14 && new HLVolty().Smooth == 0, "defaults");
foreach (var (n, smooth) in new[] { (0, 0), (-1, 0), (1, -1), (14, 16) })
{
    try { Run([], n, smooth); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
try { new HLVolty().Execute(null!); throw new Exception("Missing source accepted"); }
catch (ArgumentNullException) { ++checks; }

var normal = Bar(100, 101, 99, 100);
var flat = Bar(100, 100, 100, 100);
var wide = Bar(100, 104, 96, 100);
var zero = Bar(0, 3, -3, 0);
var gap = Bar(110, 111, 109, 110);
foreach (int m in Enumerable.Range(0, 16))
foreach (int length in new[] { 0, 1, 2, 3, 4, 5, 6, 60 + m, 61 + m, 201 })
{
    Compare(Run(Enumerable.Repeat(normal, length).ToArray(), 14, m),
        Enumerable.Repeat(2.0, length).ToArray(), "constant range");
    Compare(Run(Enumerable.Repeat(flat, length).ToArray(), 14, m), new double[length], "constant price");
}
Compare(Run([normal, wide, flat], 3), [2, 5, 2.5], "EMA starts with first width");
Compare(Run([normal, zero, normal], 3), [2, double.NaN, 3], "zero midpoint keeps EMA");
Compare(Run([flat, gap], 1), [0, 100.0 * 2 / 110], "overnight gap excluded");
Compare(Run([Bar(1, double.MaxValue, double.MaxValue * 0.5, 1)], 1), [200.0/3], "huge prices");
Compare(Run([Bar(0, double.MaxValue, -double.MaxValue * 0.5, 1)], 1), [600], "huge span");
foreach (var invalid in new[] { null, Bar(0, double.NaN, 99, 0), Bar(0, 101, double.NegativeInfinity, 0),
    Bar(0, 99, 101, 0) })
    Compare(Run([normal, invalid!, wide, normal], 3), [2, double.NaN, 8, 5], "restart");

int[] periods = [.. Enumerable.Range(1, 100), 101, 200, 400, 685, 686, int.MaxValue];
void Matrix(IDataBar[] sample)
{
    foreach (int p in periods)
    foreach (int smooth in Enumerable.Range(0, 16))
    {
        var result = Run(sample, p, smooth);
        Compare(result, Expected(sample, p, smooth), $"period {p}, smooth {smooth}");
        if (smooth != 0)
            Check(result.Take(smooth + 60).SequenceEqual(Run(sample, p).Take(smooth + 60)), "JMA start");
    }
}
var data = Enumerable.Range(0, 360).Select(i => i switch
{
    165 => zero, 244 => null!, 286 => Bar(0, double.NaN, 98, 0),
    160 or 320 => wide, _ => Bar(100, 101 + i % 7, 99 - i % 5, 100)
}).ToArray();
Matrix(data);
foreach (int m in new[] { 0, 1, 5, 15 })
{
    var full = Run(data, 14, m);
    for (int len = 0; len < data.Length; ++len)
        Compare(Run(data[..len], 14, m), full.Take(len).ToArray(), "closed bars");
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = file.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        Bar(b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Matrix(actual);
    foreach (int n in new[] { 1, 9, 14, 30, 50, 100, 200 })
        Compare(Run(actual, n), file.RootElement.GetProperty("Pct" + n).EnumerateArray()
            .Select(v => v.GetDouble()).ToArray(), "Lab EMA");
    foreach (int m in new[] { 1, 5, 10, 15 })
        Compare(Run(actual, 14, m), file.RootElement.GetProperty("Filtered" + m).EnumerateArray()
            .Select(v => v.GetDouble()).ToArray(), "Lab JMA");
    Console.WriteLine($"Lab bars={actual.Length}, {periods.Length} periods x 16 smoothing settings.");
}
Console.WriteLine($"High-Low Range passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
