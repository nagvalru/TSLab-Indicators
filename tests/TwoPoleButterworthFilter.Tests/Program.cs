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
    // Use the uncentered recurrence in decimal arithmetic.
    double theta = Math.PI * Math.Sqrt(2) / period;
    decimal a = (decimal)Math.Exp(-theta);
    decimal b = 2 * a * (decimal)Math.Cos(theta);
    decimal c = (decimal)Math.Exp(-2 * theta);
    decimal gain = (1 - b + c) / 4;
    var x = new decimal[high.Length];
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
        x[i] = ((decimal)high[i] + (decimal)low[i]) / 2;
        y[i] = i - start < 4 ? x[i] :
            gain * (x[i] + 2 * x[i - 1] + x[i - 2])
            + b * y[i - 1] - c * y[i - 2];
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

var filter = new TwoPoleButterworthFilter();
Check(filter.CutoffPeriod == 15, "default");
var random = new Random(110);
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
    var recovered = filter.Execute(bad);
    Equal(recovered, Reference(highGap, lowGap, p), "recovery " + p, 1e-8);
    Equal(recovered.Skip(912).ToArray(), filter.Execute(Source(h[912..], l[912..])), "restart");
    foreach (int n in new[] { 501, 505, 506, 881, 912, 917 })
        Equal(filter.Execute(Source(highGap[..n], lowGap[..n])), recovered.Take(n).ToArray(), "gap prefix");
    foreach (int n in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 63, 64, 203, 500 })
        Equal(filter.Execute(Source(h[..n], l[..n])), full.Take(n).ToArray(), "prefix");
    Equal(filter.Execute(source), full, "reuse");
}

foreach (int p in new[] { int.MinValue, 0, 71, int.MaxValue })
{
    filter.CutoffPeriod = p;
    Equal(filter.Execute(source), Reference(h, l, Math.Clamp(p, 1, 70)), "limits", 1e-8);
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
Console.WriteLine($"TwoPoleButterworthFilter: {checks} checks passed, max error {maxError:R}.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
