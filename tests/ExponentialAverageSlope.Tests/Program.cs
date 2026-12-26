using System.Reflection;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

static ISecurity Source(double[][] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars.Select((v, i) => (IDataBar)new DataBar(
        new DateTime(2026, 1, 1).AddMinutes(i), v[2], v[0], v[1], v[2], 1, 0)).ToArray();
    return instrument;
}

static double[][] Series(params double[] values) => values.Select(v => new[] { v, v, v }).ToArray();
static IList<double> Run(double[][] data, int p = 15, int lag = 2, double threshold = 3) =>
    new ExponentialAverageSlope { EMAperiod = p, BarsNumber = lag, Sense = threshold }.Execute(Source(data));

static void Check(IList<double> actual, IList<double> expected, string label)
{
    if (actual.Count != expected.Count) throw new Exception(label + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (actual[i].Equals(expected[i])) continue;
        if (!double.IsFinite(actual[i]) || !double.IsFinite(expected[i]) ||
            Math.Abs(actual[i] - expected[i]) > 1e-10 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"{label} at {i}: {actual[i]:R} vs {expected[i]:R}");
    }
}

// Independent batch reference with decimal weights and explicit indexing.
static double[] Reference(double[][] x, int period, int lag, double threshold)
{
    var ema = new decimal[x.Length];
    var result = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        decimal sum = (decimal)x[i][0] + (decimal)x[i][1];
        ema[i] = i == 0 ? sum / 2 : (sum + (period - 1) * ema[i - 1]) / (period + 1);
        if (i < period || i < lag) continue;
        decimal change = ema[i] - ema[i - lag];
        if (Math.Abs(change) > (decimal)threshold) result[i] = (double)change;
    }
    return result;
}

var block = new ExponentialAverageSlope();
if (block.EMAperiod != 15 || block.BarsNumber != 2 || block.Sense != 3) throw new Exception("defaults");
Check(Run([]), Array.Empty<double>(), "empty");
Check(Run(Series(50)), [0], "first");
Check(Run(Series(Enumerable.Repeat(50.0, 100).ToArray())), new double[100], "flat");
Check(Run(Series(10, 13, 10, 14, 10, 12, 10), 1, 1), [0, 0, 0, 4, -4, 0, 0], "strict threshold");
Check(Run(Series(1, 3, 5, 7, 9), 1, 3), [0, 0, 0, 6, 6], "signed total change");
Check(Run(Series(1, 3, 5, 7, 9), 3, 1, 0), [0, 0, 0, 1.75, 1.875], "seed and delay");
Check(Run(Series(25, 25, 45, 25, 25), 2, 1, 0), [0, 0, 40.0 / 3, -80.0 / 9, -80.0 / 27], "spike");
Check(Run([[12, 8, 8], [12, 8, 12], [20, 10, 11]], 1, 1, 0), [0, 0, 5], "midpoint only");
foreach (int k in new[] { 0, 1 })
{
    var gap = Series(10, 12, 16, 5, 7, 8, 12, 10);
    gap[3][k] = k == 1 ? double.NegativeInfinity : double.NaN;
    Check(Run(gap, 2, 2, 0), new double[] { 0, 0, 40.0 / 9, double.NaN }
        .Concat(Run(gap[4..], 2, 2, 0)).ToArray(), "restart");
}
Check(Run(Series(2, double.MaxValue, 4, 6), 1, 1, 0), [0, double.NaN, 0, 2], "overflow");
var rng = new Random(63);
var candles = Enumerable.Range(0, 601).Select(i =>
{
    double c = 1000 + rng.Next(-150, 151) + (i % 7) * 0.125;
    return new[] { c + rng.Next(32), c - rng.Next(18), c };
}).ToArray();
int points = 0;
foreach (int p in new[] { 1, 2, 3, 15, 50 })
foreach (int lag in new[] { 1, 2, 5, 20 })
foreach (double threshold in new[] { 0, 0.1, 3, 20 })
{
    var output = Run(candles, p, lag, threshold);
    Check(output, Reference(candles, p, lag, threshold), "reference");
    points += output.Count;
    foreach (var n in new[] { 0, 1, 2, p, lag, p + 1, lag + 1, 305, 600 }.Distinct())
    {
        if (!output.Take(n).SequenceEqual(Run(candles[..n], p, lag, threshold))) throw new Exception("future bars");
        points += n;
    }
}
Check(Run(candles, 0, 21, -1), Run(candles, 1, 20, 0), "bounds");
Check(Run(candles, 51, 0, 30), Run(candles, 50, 1, 20), "reverse bounds");
Check(Run(candles, 15, 2, double.NaN), Run(candles), "invalid threshold");
Check(block.Execute(Source(candles)), Reference(candles, 15, 2, 3), "reuse");
Check(block.Execute(Source(Series(2, 5, 1))), [0, 0, 0], "instrument change");
Console.WriteLine($"EMA Slope OK. {points} reference and prefix values, 80 combinations plus edge cases.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
