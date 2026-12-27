using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
static ISecurity Source(double[] h, double[] l)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = h.Select((value, i) =>
        (IDataBar)new DataBar(new DateTime(2026, 1, 1).AddMinutes(i),
            value, value, l[i], l[i], 1, 0)).ToArray();
    return instrument;
}

static IList<double> Filter(double[] h, double[] l, int period = 12, int slow = 0) =>
    new OptimalTrackingFilter { Period = period, SlowingPeriod = slow }.Execute(Source(h, l));

void Equal(IList<double> actual, IList<double> expected, string key, double tolerance = 0)
{
    if (actual.Count != expected.Count) throw new Exception(key + " length");
    checks++;
    for (int i = 0; i < expected.Count; i++)
    {
        checks++;
        if (actual[i].Equals(expected[i])) continue;
        if (!double.IsFinite(actual[i]) || !double.IsFinite(expected[i]) ||
            Math.Abs(actual[i] - expected[i]) > tolerance)
            throw new Exception($"{key}[{i}]: {actual[i]:R} expected {expected[i]:R}");
    }
}

// Rebuild every window and both exponential sums directly, then use Ehlers' original gain.
static double[] Reference(double[] h, double[] l, int period, int slow)
{
    double[] y = new double[h.Length], price = new double[h.Length], spread = new double[h.Length];
    int first = 0;
    double decay = (period - 1.0) / (period + 1);
    for (int i = 0; i < y.Length; i++)
    {
        if (h[i] < l[i] || !double.IsFinite(h[i]) || !double.IsFinite(l[i]))
        {
            first = i + 1;
            y[i] = double.NaN;
            continue;
        }
        int start = Math.Max(first, i - Math.Max(1, slow) + 1);
        double high = h[start..(i + 1)].Max(), low = l[start..(i + 1)].Min();
        price[i] = (high + low) / 2;
        spread[i] = (high - low) / 2;
        double a = 0, b = 0, power = 1;
        for (int j = i; j > first; j--)
        {
            a += power * (1 - decay) * (price[j] - price[j - 1]);
            b += power * (1 - decay) * spread[j];
            power *= decay;
        }
        b += power * spread[first];
        if (i == first || b == 0)
        {
            y[i] = price[i];
            continue;
        }
        double lambda = Math.Abs(a / b);
        double weight = (lambda * Math.Sqrt(lambda * lambda + 16) - lambda * lambda) / 8;
        y[i] = weight * price[i] + (1 - weight) * y[i - 1];
    }
    return y;
}

var defaults = new OptimalTrackingFilter();
if (defaults.Period != 12 || defaults.SlowingPeriod != 0) throw new Exception("defaults");
Equal(Filter([], []), [], "empty");
Equal(Filter([12], [8]), [10], "first");
Equal(Filter([11, 12], [9, 10], 9), [10, 10 + (Math.Sqrt(401) - 1) / 200], "alpha 0.2", 1e-14);
double[] flat = Enumerable.Repeat(50d, 800).ToArray();
double[] ticks = [.. flat, 100, 102, 103, 0, -50, 0];
double[] fromZero = [0, 1, 2, 3, 4];
double[] equalHighs = Enumerable.Repeat(51d, flat.Length).ToArray();
double[] equalLows = Enumerable.Repeat(49d, flat.Length).ToArray();
foreach (int p in new[] { 5, 9, 12, 40 })
{
    Equal(Filter(ticks, ticks, p), ticks, "no spread");
    Equal(Filter(fromZero, fromZero, p), fromZero, "from zero");
    Equal(Filter(equalHighs, equalLows, p, 20), flat, "flat");
    double[] h = [51, .. ticks], l = [49, .. ticks];
    Equal(Filter(h, l, p), ticks.Prepend(50d).ToArray(), "vanishing spread", 1e-12);
}
double m = double.MaxValue;
Equal(Filter([m, -m, m], [m, -m, m]), [m, -m, m], "extreme quotes");
double[] badH = [17, 8, double.NaN, 4, 5, 6, 1, 7, double.PositiveInfinity, 8, 5];
double[] badL = [7, 7, 2, 1, 2, 4, 2, 1, 5, 6, double.NegativeInfinity];
foreach (int s in new[] { 0, 1, 2, 20 })
    Equal(Filter(badH, badL, 12, s), Reference(badH, badL, 12, s), "restart", 1e-12);

var rng = new Random(940);
double[] center = Enumerable.Range(0, 120).Select(i => i % 23 - 13 + rng.NextDouble()).ToArray();
double[] high = center.Select(x => x + rng.NextDouble()).ToArray();
double[] low = center.Select(x => x - rng.NextDouble()).ToArray();
var input = Source(high, low);
for (int p = 5; p <= 40; p++)
for (int s = 0; s <= 20; s++)
{
    var f = new OptimalTrackingFilter { Period = p, SlowingPeriod = s };
    var y = f.Execute(input);
    Equal(y, Reference(high, low, p, s), $"direct {p}/{s}", 1e-11);
    Equal(Filter(high[..71], low[..71], p, s), y.Take(71).ToArray(), "prefix");
}
Equal(Filter(high, low), Filter(high, low, 12, 1), "one bar");
Equal(Filter(high, low, 4, -1), Filter(high, low, 5, 0), "minimum");
Equal(Filter(high, low, 70, 21), Filter(high, low, 40, 20), "maximum");
double[] trend = Enumerable.Range(0, 3200).Select(i => 100d + i % 50).ToArray();
IList<double> Shift(double x) => Filter(trend.Select(t => t + x + 1).ToArray(),
    trend.Select(t => t + x - 1).ToArray(), 40);
Equal(Shift(10000).Select(x => x - 10000).ToArray(), Shift(0), "translation", 1e-10);

if (args.Length == 2)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var src = data.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    var h = src.Select(bar => bar.GetProperty("high").GetDouble()).ToArray();
    var l = src.Select(bar => bar.GetProperty("low").GetDouble()).ToArray();
    var bars = Source(h, l);
    using var old = JsonDocument.Parse(File.ReadAllBytes(args[1]));
    int count = 0, changes = 0, last = -1;
    double max = 0, maxError = 0;
    foreach (var row in old.RootElement.EnumerateArray())
    {
        int p = row.GetProperty("p").GetInt32(), s = row.GetProperty("slow").GetInt32();
        var y = new OptimalTrackingFilter { Period = p, SlowingPeriod = s }.Execute(bars);
        var reference = Reference(h, l, p, s);
        Equal(y, reference, "full history", 1e-8);
        var legacy = row.GetProperty("y").EnumerateArray().Select(v => v.GetDouble()).ToArray();
        if (legacy.Length != y.Count) throw new Exception("archive length");
        for (int i = 0; i < y.Count; i++)
        {
            maxError = Math.Max(maxError, Math.Abs(y[i] - reference[i]));
            double diff = Math.Abs(y[i] - legacy[i]);
            if (diff > 1e-8)
            {
                changes++;
                last = Math.Max(last, i);
            }
            max = Math.Max(max, diff);
            count++;
        }
    }
    Console.WriteLine($"Archive: {count} compared, max error {maxError:R} vs direct sums.");
    Console.WriteLine($"Legacy: {changes} above 1e-8, max {max:R}, last index {last}.");
}
Console.WriteLine($"OptimalTrackingFilter: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
