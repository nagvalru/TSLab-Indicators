using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
static ISecurity Source(double[] high, double[] low)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = high.Select((h, i) =>
        (IDataBar)new DataBar(new DateTime(2026, 1, 1).AddMinutes(i),
            h, h, low[i], low[i], 1, 0)).ToArray();
    return instrument;
}

static double[] Reference(double[] high, double[] low, int period)
{
    // Direct recurrence in decimal arithmetic. Compute the normalization
    // from the sum of the three feedback coefficients.
    double theta = Math.PI / period;
    decimal a = (decimal)Math.Exp(-theta);
    decimal b = 2 * a * (decimal)Math.Cos(theta * Math.Sqrt(3));
    decimal c = a * a;
    decimal f1 = b + c, f2 = -c - b * c, f3 = c * c;
    decimal gain = 1 - f1 - f2 - f3;
    var y = new decimal[high.Length];
    var values = new double[high.Length];
    int start = 0;
    for (int i = 0; i < values.Length; ++i)
    {
        if (!double.IsFinite(high[i]) || !double.IsFinite(low[i]) || high[i] < low[i])
        {
            start = i + 1;
            values[i] = double.NaN;
            continue;
        }
        decimal midpoint = ((decimal)high[i] + (decimal)low[i]) / 2;
        y[i] = i - start < 4 ? midpoint :
            gain * midpoint
            + f1 * y[i - 1] + f2 * y[i - 2] + f3 * y[i - 3];
        values[i] = (double)y[i];
    }
    return values;
}

double maxError = 0;
void Check(bool ok, string key)
{
    checks++;
    if (!ok) throw new Exception(key);
}

void Equal(IList<double> actual, IList<double> expected, string key, double tolerance = 0)
{
    Check(actual.Count == expected.Count, key + " length");
    for (int i = 0; i < expected.Count; i++)
    {
        checks++;
        if (actual[i].Equals(expected[i])) continue;
        double error = Math.Abs(actual[i] - expected[i]);
        if (!(error <= tolerance))
            throw new Exception($"{key} index {i}: {actual[i]:R} vs {expected[i]:R}");
        maxError = Math.Max(maxError, error);
    }
}

var filter = new ThreePoleSuperSmootherFilter();
Check(filter.CutoffPeriod == 15, "default");
// Immediately after initialization a unit impulse receives the full
// input gain. The Butterworth variant would produce only one eighth.
double[] firstImpulse = [0, 0, 0, 0, 1];
var impulse = Source(firstImpulse, firstImpulse);
double q = Math.PI / 15;
double r = Math.Exp(-q);
double gain15 = (1 - 2 * r * Math.Cos(Math.Sqrt(3) * q) + r * r) * (1 - r * r);
Equal(filter.Execute(impulse), [0, 0, 0, 0, gain15], "first impulse", 1e-14);

var random = new Random(106);
double[] l = Enumerable.Range(0, 2048).Select(i =>
    50000 + 125 * Math.Sin(i * 0.06) + random.NextDouble() * 10).ToArray();
double[] h = l.Select(x => x + random.NextDouble() * 5).ToArray();
var source = Source(h, l);
double[] flat = Enumerable.Repeat(50000d, 1501).ToArray();
var flatSource = Source(flat, flat);
double[] pulse = new double[700];
pulse[99] = 1;
var pulseSource = Source(pulse, pulse);
var highGap = (double[])h.Clone();
var lowGap = (double[])l.Clone();
highGap[500] = double.NaN;
lowGap[880] = double.NegativeInfinity;
highGap[910] = double.PositiveInfinity;
lowGap[911] = h[911] + 1;
var bad = Source(highGap, lowGap);
for (int p = 1; p <= 70; ++p)
{
    filter.CutoffPeriod = p;
    var full = filter.Execute(source);
    Equal(full, Reference(h, l, p), "variable " + p, 1e-8);
    Equal(filter.Execute(flatSource), flat, "flat " + p);
    Equal(filter.Execute(pulseSource), Reference(pulse, pulse, p), "pulse " + p, 1e-12);
    Equal(filter.Execute(bad), Reference(highGap, lowGap, p), "recovery " + p, 1e-8);
    foreach (int n in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 63, 64, 203, 500 })
        Equal(filter.Execute(Source(h[..n], l[..n])), full.Take(n).ToArray(), "prefix");
    Equal(filter.Execute(source), full, "reuse");
}

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var rows = file.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    var highs = rows.Select(q => q.GetProperty("high").GetDouble()).ToArray();
    var lows = rows.Select(q => q.GetProperty("low").GetDouble()).ToArray();
    var candles = Source(highs, lows);
    var results = new List<object>();
    for (int p = 1; p <= 70; p++)
    {
        filter.CutoffPeriod = p;
        var y = filter.Execute(candles);
        Equal(y, Reference(highs, lows, p), "BTC " + p, 1e-8);
        results.Add(new { p, y });
    }
    if (args.Length > 1) File.WriteAllText(args[1], JsonSerializer.Serialize(results));
}
Console.WriteLine($"ThreePoleSuperSmootherFilter: {checks} checks passed, max error {maxError:R}.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
