using System.Reflection;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
void Equal(double actual, double expected)
{
    Check(actual.Equals(expected) || (double.IsFinite(actual) && double.IsFinite(expected)
        && Math.Abs(actual - expected) <= 1e-13 * Math.Abs(expected)), $"{actual:R} vs {expected:R}");
}
static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}
static IDataBar Bar(double o, double h, double l, double c = 1) =>
    new DataBar(new DateTime(2026, 1, 1), o, h, l, c, 1, 0);
static IDataBar Flat(double v) => Bar(v, v, v, v);
static IList<double> Run(int n, params IDataBar[] bars) =>
    new OpenToLwma { LWMAperiod = n }.Execute(Source(bars));
Check(new OpenToLwma().LWMAperiod == 15, "default");
Check(Run(3).Count == 0, "empty");
foreach (double v in new[] { 42, -42, 0.1, 778.31, 1e80, 1e-80, 1e-300, double.MaxValue, double.Epsilon })
foreach (int n in new[] { 1, 3, 15, 25 })
{
    var data = Enumerable.Repeat(Flat(v), 32).ToArray();
    foreach (int length in new[] { 1, n - 1, n, n + 1, 32 })
    {
        var series = Run(n, data[..length]);
        Check(series.Count == length, "short input");
        for (int i = 0; i < length; i++) Check(i < n - 1 ? double.IsNaN(series[i]) : series[i] == 1, "flat price");
    }
}
Equal(Run(3, Flat(1), Flat(2), Flat(3))[2], Math.Pow(18.0 / 14, 5));
Equal(Run(1, Bar(12, 14, 6, 10))[0], Math.Pow(1.2, 5));
Equal(Run(1, Bar(0, 3, -1))[0], 0);
Equal(Run(1, Bar(1, 2, -2))[0], double.NaN);
Equal(Run(2, Flat(-2), Flat(1))[1], double.NaN);
Equal(Run(1, Bar(-1, 3, -1))[0], -1);
Equal(Run(1, Bar(1e97, 1, 1))[0], double.NaN);
Equal(Run(0, Flat(2))[0], 1);
Equal(Run(26, Enumerable.Repeat(Flat(4), 25).ToArray())[24], 1);
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    foreach (var gap in new[] { Bar(1, bad, 1), Bar(1, 1, bad), Bar(bad, 1, 1) })
    {
        var seq = Run(2, Flat(1), gap, Flat(1), Flat(1));
        Equal(seq[1], double.NaN);
        Equal(seq[2], double.IsFinite(gap.Open) ? double.NaN : 1);
        Equal(seq[3], 1);
    }
}
// Independent decimal reference in reverse chronological order.
// Deliberately vary both the open and close independently of the midpoint.
var random = new Random(82);
var candles = Enumerable.Range(0, 1501).Select(i =>
{
    double mid = 300 + random.Next(500) / 8.0;
    return Bar(mid + random.Next(-16, 17) / 4.0, mid + 6, mid - 6, mid + i % 4);
}).ToArray();
var block = new OpenToLwma();
for (int n = 1; n <= 25; n++)
{
    block.LWMAperiod = n;
    var values = block.Execute(Source(candles));
    Check(values.Count == candles.Length, "length");
    for (int i = 0; i < values.Count; i++)
    {
        if (i < n - 1) { Equal(values[i], double.NaN); continue; }
        decimal weighted = 0, total = 0;
        for (int j = 0; j < n; j++)
        {
            var bar = candles[i - j];
            weighted += (n - j) * ((decimal)bar.High + (decimal)bar.Low) / 2;
            total += n - j;
        }
        decimal r = (decimal)candles[i].Open * total / weighted;
        Equal(values[i], (double)(r * r * r * r * r));
    }
    for (int length = 0; length < 81; length++)
        Check(values.Take(length).SequenceEqual(block.Execute(Source(candles[..length]))), "prefix");
    var changed = candles[..];
    changed[19] = Bar(120, 140, 80);
    var updated = block.Execute(Source(changed));
    for (int i = 0; i < updated.Count; i++)
        if (i < 19 || i >= 19 + n) Check(updated[i].Equals(values[i]), "stale window");
    Check(updated[Math.Max(n - 1, 19)] != values[Math.Max(n - 1, 19)], "correction");
}
Console.WriteLine($"OpenToLwma OK. {checks} checks, all 25 periods.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
