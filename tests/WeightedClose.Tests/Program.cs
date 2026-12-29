using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

var block = new WeightedClose();
int checks = 0, real = 0;
double[] Run(params Bar[] bars)
{
    var sec = DispatchProxy.Create<ISecurity, Feed>();
    ((Feed)(object)sec).Set(bars);
    var values = block.Execute(sec);
    if (values.Count != bars.Length) throw new Exception("Bar count changed");
    return values.ToArray();
}
void Check(double value, double expected, string id, double tolerance = 0)
{
    if (!value.Equals(expected) &&
        (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > tolerance))
        throw new Exception($"{id}: {value:R} vs {expected:R}");
    checks++;
}
void Compare(Bar[] bars, string label)
{
    var values = Run(bars);
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        // Compute the distance from the close to the high and low separately.
        decimal c = (decimal)b.close;
        decimal change = ((decimal)b.high - c - (c - (decimal)b.low)) / 4m;
        double expected = (double)(c + change);
        Check(values[i], expected, $"{label} bar {i}", Math.Abs(Math.BitIncrement(expected) - expected) * 2);
        if (values[i] < b.low || values[i] > b.high) throw new Exception("Outside bar");
    }
}
Run();
var samples = new Bar[] { new(100, 0, 100), new(100, 0, 0), new(100, 0, 50),
    new(5, -5, 0), new(-1, -5, -3), new(0.3, 0.1, 0.2), new(0.2, 0.1, 0.15),
    new(10.2, 10, 10.1), new(35, 10, 15), new(11, 1, 10) };
var expectedValues = new[] { 75d, 25, 50, 0, -3, 0.2, 0.15, 10.1, 18.75, 8 };
for (int n = 1; n <= samples.Length; n++)
{
    var result = Run(samples[..n]);
    for (int i = 0; i < n; i++) Check(result[i], expectedValues[i], "prefix");
}
double max = double.MaxValue;
foreach (double x in new[] { 0, 0.1, -0.5, 1e-310, double.Epsilon, max, -max, 1e28 })
    foreach (var value in Run(Enumerable.Repeat(new Bar(x, x, x), 127).ToArray())) Check(value, x, "flat");
var large = Run(new(max, -max, 1), new(max, max / 2, max), new(1e17, -1e17, 1),
    new(1.25e-24, 0.75e-24, 1e-24), new(Math.BitIncrement(Math.BitIncrement(1)), 1, Math.BitIncrement(1)));
Check(large[0], 0.5, "cancellation");
Check(large[1], max * 0.875, "overflow", 2e292);
Check(large[2], 0.5, "offset");
Check(large[3], 1e-24, "tiny", 2e-40);
Check(large[4], Math.BitIncrement(1), "one ULP");
// Quotes with more than eight decimals must not be rounded to the fast path.
var precise = Run(new(1.000000000003, 1, 1.000000000002), new(1e-10, 0, 0), new(10000000, -10000000, 0.00000001));
Check(precise[0], 1.00000000000175, "precise", 3e-16);
Check(precise[1], 2.5e-11, "narrow", 0);
Check(precise[2], 0.000000005, "wide", 0);
foreach (var x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var gap = Run(new(4, 0, 3), new(x, 0, 1), new(4, x, 2), new(4, 0, x), new(5, 3, 4));
    Check(gap[0], 2.5, "before");
    for (int i = 1; i < 4; i++) Check(gap[i], double.NaN, "gap");
    Check(gap[4], 4, "recovery");
}
var random = new Random(209);
var history = Enumerable.Range(0, 100001).Select(i =>
{
    int c = random.Next(-900000, 900000);
    return new Bar((c + random.Next(5000)) / 100d, (c - random.Next(5000)) / 100d, c / 100d);
}).ToArray();
Compare(history, "random");
var first = Run(history[..100000]);
var extended = Run(history);
for (int i = 0; i < first.Length; i++) Check(extended[i], first[i], "append");
var shifted = Run(history[5000..]);
for (int i = 0; i < shifted.Length; i++) Check(shifted[i], extended[i + 5000], "shift");
foreach (var path in args)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(path));
    var bars = data.RootElement.GetProperty("Src").Deserialize<Bar[]>()!;
    Compare(bars, path);
    if (data.RootElement.TryGetProperty("ViaMiddle", out var series))
    {
        var native = series.Deserialize<double[]>()!;
        var actual = Run(bars);
        for (int i = 0; i < actual.Length; i++) Check(actual[i], native[i], "native", 2e-11);
    }
    real += bars.Length;
}
Console.WriteLine($"WeightedClose passed {checks} values, real bars {real}.");

public record Bar(double high, double low, double close);
public class Feed : DispatchProxy
{
    private IDataBar[] _bars = [];
    private double[] _high = [], _low = [], _close = [];

    public void Set(Bar[] bars)
    {
        _bars = new IDataBar[bars.Length];
        _high = bars.Select(b => b.high).ToArray();
        _low = bars.Select(b => b.low).ToArray();
        _close = bars.Select(b => b.close).ToArray();
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_Bars" => _bars,
        "get_ClosePrices" => _close,
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
