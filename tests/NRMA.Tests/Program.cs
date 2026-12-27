using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
static ISecurity Source(double[] prices, double firstOpen = 99)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = prices.Select((v, i) =>
        (IDataBar)new DataBar(new DateTime(2026, 1, 1).AddMinutes(i),
            i == 0 ? firstOpen : v, v, v, v, 1, 0)).ToArray();
    return instrument;
}

void Equal(IList<double> a, IList<double> b, string key, double tolerance = 0)
{
    if (a.Count != b.Count) throw new Exception(key + " length");
    checks++;
    for (int i = 0; i < a.Count; i++)
    {
        checks++;
        if (a[i].Equals(b[i])) continue;
        if (!double.IsFinite(a[i]) || !double.IsFinite(b[i]) || Math.Abs(a[i] - b[i]) > tolerance)
            throw new Exception($"{key}[{i}]: {a[i]:R} expected {b[i]:R}");
    }
}

// Use decimal prices, the previous stop and a direct rolling average.
static double[] Reference(double[] prices, double firstOpen, NRMA p)
{
    var raw = new List<decimal>();
    var line = new List<double>();
    decimal stop = 0, fraction = (decimal)p.K / 100;
    bool up = false;
    foreach (double value in prices)
    {
        if (!double.IsFinite(value) || value <= 0)
        {
            raw.Clear();
            line.Add(double.NaN);
            continue;
        }
        decimal x = (decimal)value;
        bool first = raw.Count == 0;
        bool turn = first || (up ? x < stop : x > stop);
        if (turn) up = first ? value > firstOpen : !up;
        decimal next = up ? x * (1 - fraction) : x * (1 + fraction);
        stop = turn ? next : up ? Math.Max(next, stop) : Math.Min(next, stop);
        decimal ratio = Math.Abs(x - stop) / (fraction * x);
        decimal gain = 2m / (p.MaMinPeriod + 1);
        for (int j = 0; j < p.Sharp; j++) gain *= ratio;
        raw.Add(first ? x : x * gain + raw[^1] * (1 - gain));
        line.Add((double)(p.ShowNRTR ? stop : raw.TakeLast(p.Smooth).Average()));
    }
    return line.ToArray();
}

var block = new NRMA();
if (block.K != .5 || block.MaMinPeriod != 2 || block.Sharp != 2 || block.Smooth != 3 || block.ShowNRTR)
    throw new Exception("defaults");

foreach (bool show in new[] { false, true })
{
    block.ShowNRTR = show;
    foreach (int count in new[] { 0, 1, 2, 3, 10, 98, 99, 100, 101, 500 })
    {
        double[] x = Enumerable.Repeat(100d, count).ToArray();
        Equal(block.Execute(Source(x)), Enumerable.Repeat(show ? 99.5 : 100d, count).ToArray(), "flat");
        Equal(block.Execute(Source(x, 100)), Enumerable.Repeat(show ? 100.5 : 100d, count).ToArray(), "doji");
    }
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0, -1 })
    {
        double[] x = [100, 120, 110, gap, 80, 80, 81, 81, 79, 78, 90, 92, 93];
        var y = block.Execute(Source(x));
        Equal(y, Reference(x, 99, block), "gap", 1e-10);
        Equal(y.Skip(4).ToArray(), block.Execute(Source(x[4..], 80)), "restart");
        for (int n = 0; n <= x.Length; n++)
            Equal(block.Execute(Source(x[..n])), y.Take(n).ToArray(), "prefix");
    }
}

int wrong = 0;
foreach (bool rising in new[] { false, true })
foreach (decimal start in new decimal[] { 100m, 1m, 0.001m, 325.6m, 47852.4m })
for (int t = 1; t <= 100; t++)
{
    block.K = t / 10.0;
    decimal touch = start * (1 + (rising ? -t : t) / 1000m);
    double tick = (double)(start / 1000000m);
    double q = double.Parse(touch.ToString(System.Globalization.CultureInfo.InvariantCulture),
        System.Globalization.CultureInfo.InvariantCulture);
    double op = (double)start + (rising ? -tick : tick);
    double[] x = [(double)start, q, q + (rising ? -tick : tick)];
    var actual = block.Execute(Source(x, op));
    if (Math.Abs(actual[1] - q) > tick || Math.Abs(actual[2] - q) < tick)
    {
        if (wrong++ < 4) Console.WriteLine($"touch {start} K={block.K} rising={rising} value={q:R} level={actual[0]:R}");
        continue;
    }
    Equal(actual, Reference(x, op, block), "touch then cross", 1e-9);
}
if (wrong != 0) throw new Exception($"false reversals or missed crosses: {wrong}");

var rng = new Random(92);
var series = Enumerable.Range(0, 301).Select(_ => rng.Next(8500, 11500) / 100.0).ToArray();
foreach (double k in new[] { .1, .5, 1.0, 10.0 })
foreach (int power in new[] { 2, 3 })
foreach (int min in new[] { 2, 10, 20 })
foreach (int length in Enumerable.Range(2, 9))
foreach (bool show in new[] { true, false })
{
    var p = new NRMA { K = k, Sharp = power, MaMinPeriod = min, Smooth = length, ShowNRTR = show };
    Equal(p.Execute(Source(series, 100)), Reference(series, 100, p), "random", 1e-9);
}

if (args.Length == 2)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var src = data.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    var prices = src.Select(b => b.GetProperty("close").GetDouble()).ToArray();
    var open = src[0].GetProperty("open").GetDouble();
    var bars = Source(prices, open);
    using var old = JsonDocument.Parse(File.ReadAllBytes(args[1]));
    int count = 0, changes = 0;
    double max = 0;
    foreach (var row in old.RootElement.EnumerateArray())
    {
        var p = new NRMA
        {
            K = row.GetProperty("k").GetDouble(), Sharp = row.GetProperty("sharp").GetInt32(),
            MaMinPeriod = row.GetProperty("min").GetInt32(), Smooth = row.GetProperty("smooth").GetInt32(),
            ShowNRTR = row.GetProperty("level").GetBoolean()
        };
        var y = p.Execute(bars);
        Equal(y, Reference(prices, open, p), "decimal", 1e-8);
        var original = row.GetProperty("values").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        if (original.Length != y.Count) throw new Exception("archive length");
        for (int i = 0; i < y.Count; i++)
        {
            var diff = Math.Abs(y[i] - original[i]);
            if (diff > 1e-8) changes++;
            max = Math.Max(max, diff);
            count++;
        }
    }
    Console.WriteLine($"Archive: {count} compared, {changes} differences above 1e-8, max {max:R}");
}
Console.WriteLine($"NRMA: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
