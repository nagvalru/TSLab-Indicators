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
static IList<double> Run(double[][] data, int p = 50, int q = 150) =>
    new AtrAdaptiveEMA { AtrPeriod1 = p, AtrPeriod2 = q }.Execute(Source(data));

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

// Independent batch reference. Include the initial zero in the expanding
// mean. True range for valid bars is the span including the previous close.
static double[] Reference(double[][] x, int p, int q)
{
    var ranges = new decimal[x.Length];
    for (int i = 1; i < x.Length; ++i)
        ranges[i] = (decimal)Math.Max(x[i][0], x[i - 1][2]) - (decimal)Math.Min(x[i][1], x[i - 1][2]);

    decimal[] Atr(int period)
    {
        var y = new decimal[x.Length];
        for (int i = 1; i < x.Length; ++i)
            y[i] = i <= period ? ranges.Take(i + 1).Average()
                : y[i - 1] + (ranges[i] - y[i - 1]) / period;
        return y;
    }

    var first = Atr(p);
    var second = Atr(q);
    decimal level = 0;
    var result = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        decimal price = (decimal)x[i][2];
        decimal weight = i <= q ? 1 : second[i] == 0 ? 0 : 2 * first[i] / ((p + 1) * second[i]);
        level = weight * price + (1 - weight) * level;
        result[i] = (double)level;
    }
    return result;
}

var block = new AtrAdaptiveEMA();
if (block.AtrPeriod1 != 50 || block.AtrPeriod2 != 150) throw new Exception("defaults");
Check(Run([]), Array.Empty<double>(), "empty");
Check(Run(Series(50)), new[] { 50.0 }, "first close");
var flat = Enumerable.Repeat(50.0, 245).ToArray();
Check(Run(Series(flat)), flat, "flat");
var burst = Series([.. flat, 150, 150, 150]);
Check(Run(burst), Reference(burst, 50, 150), "resume after zero denominator");
Check(Run(Series(1, 2, 4, 4, 4, 9), 4, 1), Reference(Series(1, 2, 4, 4, 4, 9), 4, 1), "only denominator zero");
if (Run(burst, 1, 200)[245] != 20050) throw new Exception("weight above one");
var gap = Series(10, 11, 12, 14, 15, 16, 21, 19, 20, 23);
foreach (int k in new[] { 0, 1, 2 })
{
    var broken = gap.Select(a => a.ToArray()).ToArray();
    broken[3][k] = k == 1 ? double.PositiveInfinity : double.NaN;
    Check(Run(broken, 2, 2), new double[] { 10, 11, 12, double.NaN }
        .Concat(Run(gap[4..], 2, 2)).ToArray(), "restart");
}
var huge = Series(1, double.MaxValue, -double.MaxValue, 4, 6);
Check(Run(huge), new[] { 1, double.MaxValue, double.NaN, 4, 6 }, "overflow");

var rng = new Random(62);
var candles = Enumerable.Range(0, 601).Select(i =>
{
    double c = 1000 + rng.Next(-150, 151) + (i % 7) * 0.125;
    return new[] { c + rng.Next(32), c - rng.Next(18), c };
}).ToArray();
int points = 0;
foreach (int p in new[] { 1, 2, 4, 10, 50, 60 })
foreach (int q in new[] { 1, 2, 5, 50, 100, 150, 200 })
{
    var output = Run(candles, p, q);
    Check(output, Reference(candles, p, q), "reference");
    points += output.Count;
    foreach (var n in new[] { 0, 1, 2, p, q, q + 1, q + 2, 305, 600 }.Distinct())
    {
        if (!output.Take(n).SequenceEqual(Run(candles[..n], p, q))) throw new Exception("future bars");
        points += n;
    }
}
Check(Run(candles, 0, 201), Run(candles, 1, 200), "bounds");
Check(Run(candles, 61, 0), Run(candles, 60, 1), "reverse bounds");
Check(block.Execute(Source(candles)), Reference(candles, 50, 150), "reuse");
Check(block.Execute(Source(burst)), Reference(burst, 50, 150), "instrument change");
Console.WriteLine($"ATR-Adaptive EMA OK. {points} reference and prefix values, 42 pairs plus edge cases.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
