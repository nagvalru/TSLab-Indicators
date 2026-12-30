using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

static ISecurity Feed(double[] highs, double[] lows)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var proxy = (Prices)instrument;
    proxy.H = highs;
    proxy.L = lows;
    return instrument;
}

static double[] Run(WilliamsAC block, double[] h, double[]? l = null) =>
    block.Execute(Feed(h, l ?? h)).ToArray();

// Reference calculation on exact eighths, using direct, independent
// arithmetic means over each trailing window rather than a running sum.
static decimal Average(List<decimal> values, int n) => values.TakeLast(n).Average();

int cases = 0, count = 0;
foreach (int length in new[] { 0, 1, 2, 4, 5, 6, 33, 34, 35, 37, 38, 39, 68, 101, 401 })
foreach (var (f, s, p) in new[] { (5,34,5), (1,1,1), (2,3,1), (1,2,2), (34,5,5), (6,34,5),
    (5,35,5), (5,34,6), (50,100,20), (100,200,50), (100,100,5), (2,3,300), (3,9,7) })
foreach (var issue in new[] { false, true })
{
    var block = new WilliamsAC { PeriodFast = f, PeriodSlow = s, SmaPeriod = p };
    double[] h = Enumerable.Range(0, length).Select(i => (i * 13 % 47 - 8) * 0.125).ToArray();
    double[] l = h.Select((v, i) => v - (i * 23 % 11) * 0.125).ToArray();
    if (issue && length > 38) h[38] = double.NaN;
    if (issue && length > 62) l[62] = double.NegativeInfinity;
    if (issue && length > 90) l[90] = h[90] + 1;
    var actual = Run(block, h, l);
    if (actual.Length != length) throw new Exception("Length");
    List<decimal> mid = [], ao = [];
    for (int i = 0; i < length; ++i)
    {
        ++count;
        if (!double.IsFinite(h[i]) || !double.IsFinite(l[i]) || l[i] > h[i])
        {
            mid.Clear();
            ao.Clear();
            if (!double.IsNaN(actual[i])) throw new Exception("Invalid bar");
            continue;
        }
        mid.Add(((decimal)h[i] + (decimal)l[i]) / 2);
        ao.Add(Average(mid, f) - Average(mid, s));
        var expected = ao[^1] - Average(ao, p);
        if (!double.IsFinite(actual[i]) || Math.Abs((double)expected - actual[i]) > 2e-15)
            throw new Exception($"At {i}, {f}/{s}/{p} expected {expected}, got {actual[i]:R}");
        if ((f == s || p == 1) && actual[i] != 0) throw new Exception("Identity");
    }
    ++cases;
}

var ac = new WilliamsAC();
if ((ac.PeriodFast, ac.PeriodSlow, ac.SmaPeriod) != (5,34,5)) throw new Exception("Defaults");
foreach (double price in new[] { 0d, -0.003, 48424.3, 1e15, 1e-14, double.MaxValue })
    if (Run(ac, Enumerable.Repeat(price, 220).ToArray()).Any(v => v != 0)) throw new Exception($"Flat {price}");
foreach (double price in new[] { 1d, 101d, 48424.3 })
foreach (double next in new[] { price, Math.BitIncrement(price), Math.BitDecrement(price) })
{
    var data = Enumerable.Repeat(price, 150).ToArray();
    data[38] = next;
    var values = Run(ac, data);
    double expected = (next - price) * 116 / 850;
    if (Math.Abs(values[38] - expected) > Math.Abs(expected) * 1e-15 || values[76..].Any(v => v != 0))
        throw new Exception($"Adjacent {next:R} got {values[38]:R}, expected {expected:R}, tail {values[76]:R}");
}
double[] ramp = Enumerable.Range(0, 200).Select(i => 100d + i).ToArray();
var result = Run(ac, ramp);
if (result[5] != 0.4 || result[37..].Any(v => v != 0))
    throw new Exception($"Constant speed {result[5]} {result[37]}");
foreach (var invalid in new[] { new WilliamsAC { PeriodFast = -1 }, new WilliamsAC { PeriodSlow = 0 }, new WilliamsAC { SmaPeriod = 0 } })
{
    try { Run(invalid, ramp); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
Console.WriteLine($"Passed {cases} combinations, {count} AC values plus flat, constant speed, zero, ULP and period checks.");

public class Prices : DispatchProxy
{
    public double[] H = [], L = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => H,
        "get_LowPrices" => L,
        _ => throw new NotSupportedException(m?.Name)
    };
}
