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
    return new NavelSma { SmaPeriod = period }.Execute(instrument).ToArray();
}

void Compare(IList<double> actual, IList<double> expected, string name, double epsilon = 1e-10)
{
    Check(actual.Count == expected.Count, name + " length");
    for (int i = 0; i < actual.Count; i++)
        Check(double.IsNaN(expected[i]) ? double.IsNaN(actual[i]) :
            Math.Abs(actual[i] - expected[i]) <= epsilon, $"{name} [{i}] {actual[i]:R} vs {expected[i]:R}");
}

// Independently sum the weighted OHLC numerators in decimal, then divide
// once per window. For the native SMA, supply one weighted price per bar.
static double[] Reference(Bar[] bars, int period, bool native)
{
    var raw = bars.Select(b => 5 * (decimal)b.close + 2 * (decimal)b.open +
        (decimal)b.high + (decimal)b.low).ToArray();
    if (native)
        return new SMA { Period = period }.Execute(raw.Select(x => (double)(x / 9)).ToArray()).ToArray();
    var y = new double[bars.Length];
    for (int i = 0; i < y.Length; i++)
    {
        int n = Math.Min(period, i + 1);
        decimal sum = 0;
        for (int j = i + 1 - n; j <= i; j++) sum += raw[j];
        y[i] = (double)(sum / (9 * n));
    }
    return y;
}

static Bar Flat(double x) => new(x, x, x, x);
var first = new Bar(80, 115, 75, 110); // weighted = 100
Check(new NavelSma().SmaPeriod == 20, "default");
Compare(Run([]), [], "empty");
Compare(Run([first]), [100], "single");
Compare(Run([first, first, first], 1), [100, 100, 100], "one");
Compare(Run([first, first, first, first], 3), [100, 100, 100, 100], "first complete");
Compare(Run([first, Flat(40), Flat(10), Flat(-5)], 3), [100, 70, 50, 15], "window");
Compare(Run([first, Flat(0)], int.MinValue), [100, 0], "minimum");
Compare(Run([first, Flat(0)], int.MaxValue), [100, 50], "maximum");

double nan = double.NaN;
foreach (double bad in new[] { nan, double.PositiveInfinity, double.NegativeInfinity })
foreach (Bar gap in new[] { first with { open = bad }, first with { high = bad },
    first with { low = bad }, first with { close = bad } })
{
    Compare(Run([gap, first, first, first, gap, gap, first, first, first], 3),
        [nan, nan, nan, 100, nan, nan, nan, nan, 100], "missing data expires");
    Compare(Run([first, first, gap, first, first, first], 3),
        [100, 100, nan, nan, nan, 100], "missing at first window");
    Compare(Run([gap, first], 1), [nan, 100], "one gap");
}
double big = double.MaxValue;
foreach (double v in new[] { 0, -27, 0.1, 4e307, big, -big, double.Epsilon })
    Compare(Run(Enumerable.Repeat(Flat(v), 64).ToArray()), Enumerable.Repeat(v, 64).ToArray(), "flat", 0);
Compare(Run([Flat(-big), Flat(big)], 3), [-big, 0], "opposite");
Compare(Run([Flat(big), Flat(big), Flat(-big), Flat(-big)], 2),
    [big, big, 0, -big], "overflow");
Compare(Run([Flat(1e30), Flat(3), Flat(-1e30), Flat(0), Flat(0), Flat(0)], 3),
    [1e30, 5e29, 1, -1e30/3, -1e30/3, 0], "expired spikes", 0);
var mix = Run([Flat(0), new Bar(big / 2, big, -big, big)], 1);
Check(double.IsFinite(mix[1]) && Math.Abs(mix[1] / big - 2d / 3) < 1e-15, "large weighted price");
var rng = new Random(88);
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
    Compare(y, Reference(bars, n, true), $"TSLab SMA {n}");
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
        var original = row.GetProperty("orig").Deserialize<double[]>()!;
        Compare(y[n..], original[n..], "original after first complete window", 1e-8);
        Compare(y, row.GetProperty("native").Deserialize<double[]>()!, "TSLab on original input", 1e-8);
        Compare(y, Reference(bars, n, false), "decimal", 1e-8);
        Compare(y, Reference(bars, n, true), "native", 1e-8);
        count += y.Length;
    }
    Console.WriteLine($"{count} prices vs decimal and native SMA, legacy after first full window.");
}
Console.WriteLine($"NavelSma: {checks} checks passed.");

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
