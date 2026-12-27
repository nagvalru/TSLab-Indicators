using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

static double[] Run(Bar[] bars, int period = 20)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Set(bars);
    return new NavelEma { EmaPeriod = period }.Execute(instrument).ToArray();
}

void Compare(IList<double> actual, IList<double> expected, string name, double epsilon = 1e-10)
{
    Check(actual.Count == expected.Count, name + " length");
    for (int i = 0; i < actual.Count; i++)
        Check(double.IsNaN(expected[i]) ? double.IsNaN(actual[i]) :
            Math.Abs(actual[i] - expected[i]) <= epsilon, $"{name} [{i}] {actual[i]:R} vs {expected[i]:R}");
}

// Rebuild from decimal numerators and weight the previous EMA directly.
// The first input for the native EMA is the first close of the segment.
static double[] Reference(Bar[] bars, int period, bool native)
{
    var result = new double[bars.Length];
    decimal prev = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        decimal price = i == 0 ? (decimal)b.close :
            ((decimal)b.open * 2 + (decimal)b.high + (decimal)b.low + (decimal)b.close * 5) / 9;
        prev = (i == 0) ? price : (prev * (period - 1) + 2 * price) / (period + 1);
        result[i] = (double)(native ? price : prev);
    }
    return native ? new EMA { Period = period }.Execute(result).ToArray() : result;
}

var first = new Bar(80, 115, 75, 110); // weighted = 100
Check(new NavelEma().EmaPeriod == 20, "default");
Compare(Run([]), [], "empty");
Compare(Run([first]), [110], "single");
Compare(Run([first, first, first], 1), [110, 100, 100], "one");
Compare(Run([first, first, first], 3), [110, 105, 102.5], "three");
Compare(Run([first, first], int.MinValue), [110, 100], "minimum");
Compare(Run([first, first], int.MaxValue), [110, 110 - 20d / 61], "maximum");
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
foreach (Bar gap in new[] { first with { open = bad }, first with { high = bad },
    first with { low = bad }, first with { close = bad } })
    Compare(Run([gap, first, first, gap, gap, first, first], 3),
        [double.NaN, 110, 105, double.NaN, double.NaN, 110, 105], "restart");

static Bar Flat(double x) => new(x, x, x, x);
double big = double.MaxValue;
foreach (double v in new[] { 0, -27, 0.1, 4e307, big, -big, double.Epsilon })
    Compare(Run(Enumerable.Repeat(Flat(v), 64).ToArray()), Enumerable.Repeat(v, 64).ToArray(), "flat", 0);
Compare(Run([Flat(-big), Flat(big), Flat(-big)], 1), [-big, big, -big], "opposite direct");
Compare(Run([Flat(-big), Flat(big)], 3), [-big, 0], "opposite smoothed");
var mix = Run([Flat(0), new Bar(big / 2, big, -big, big)], 1);
Check(double.IsFinite(mix[1]) && Math.Abs(mix[1] / big - 2d / 3) < 1e-15, "large weighted price");
var rng = new Random(87);
var prices = Enumerable.Range(0, 349).Select(i =>
{
    double o = rng.Next(-700, 700) * .125, c = rng.Next(-700, 700) * .125;
    return new Bar(o, Math.Max(o, c) + 2, Math.Min(o, c) - 3, c);
}).ToArray();
var runs = new[] { prices, prices.Reverse().ToArray(), prices[..1], prices[..2] };
for (int n = 1; n <= 60; n++)
foreach (var bars in runs)
{
    var y = Run(bars, n);
    Compare(y, Reference(bars, n, false), $"decimal {n}");
    Compare(y, Reference(bars, n, true), $"TSLab EMA {n}");
    foreach (var k in new[] { 0, 1, 2, n - 1, n, n + 1, bars.Length - 1 }.Where(k => k < bars.Length))
        Compare(Run(bars[..k], n), y[..k], $"prefix {n}/{k}", 0);
}
if (args.Length == 2)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = doc.RootElement.GetProperty("Src").Deserialize<Bar[]>()!;
    using var legacy = JsonDocument.Parse(File.ReadAllBytes(args[1]));
    int count = 0;
    foreach (var row in legacy.RootElement.EnumerateArray())
    {
        int n = row.GetProperty("n").GetInt32();
        var y = Run(bars, n);
        Compare(y, row.GetProperty("orig").Deserialize<double[]>()!, "original", 1e-8);
        Compare(y, Reference(bars, n, false), "decimal", 1e-8);
        Compare(y, Reference(bars, n, true), "native", 1e-8);
        count += y.Length;
    }
    Console.WriteLine($"{count} prices vs original, decimal and native EMA.");
}
Console.WriteLine($"NavelEma: {checks} checks passed.");

public record Bar(double open, double high, double low, double close);
public class BarSource : DispatchProxy
{
    private IDataBar[] _bars = [];
    private double[] _open = [], _high = [], _low = [], _close = [];

    public void Set(Bar[] bars)
    {
        _bars = new IDataBar[bars.Length];
        _open = bars.Select(x => x.open).ToArray();
        _high = bars.Select(x => x.high).ToArray();
        _low = bars.Select(x => x.low).ToArray();
        _close = bars.Select(x => x.close).ToArray();
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_Bars" => _bars,
        "get_ClosePrices" => _close,
        "get_OpenPrices" => _open,
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
