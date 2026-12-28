using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var block = new PVT();
int checks = 0;
IList<double> Run(double[] prices, double[] volumes, int period = 1)
{
    var sec = DispatchProxy.Create<ISecurity, Feed>();
    var feed = (Feed)(object)sec;
    feed.Closes = prices;
    feed.Volumes = volumes;
    block.Period = period;
    return block.Execute(sec);
}
void Check(IList<double> actual, IList<double> expected, string label, double tolerance = 2e-12)
{
    if (actual.Count != expected.Count) throw new Exception(label + " length");
    for (int i = 0; i < expected.Count; i++)
    {
        double a = actual[i], b = expected[i];
        if (double.IsNaN(b) ? !double.IsNaN(a) :
            !double.IsFinite(a) || Math.Abs(a - b) > tolerance * Math.Max(1, Math.Abs(b)))
            throw new Exception($"{label} at {i}: expected {b:R}, got {a:R}");
        ++checks;
    }
}

if (block.Period != 1 || Run([], []).Count != 0) throw new Exception("defaults or empty");
try { block.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
Check(Run([10], [50]), [0], "single");
Check(Run([10, 11, 12], [1, 1, 1], 3), [0, 0, 0], "short");
Check(Run([10, 11, 12, 9], [1, 1, 5, 11], 2), [0, 0, 1, -1], "lag");
Check(Run([10, 11, 10, 11], [1, 0, 0, 20]), [0, 0, 0, 2], "no volume");
Check(Run([10, 0, 10, 11, 12], [4, 2, 7, 10, 110]), [0, -2, double.NaN, 1, 11], "zero base");
Check(Run([0, 0, 10, 11], [1, 0, 1, 10]), [0, double.NaN, double.NaN, 1], "zero to zero");
Check(Run([1, 2, 4, 2, 4], [0, 1e16, 1, 2e16, 1]), [0, 1e16, 1e16, 1, 2], "cancel", 0);
Check(Run([1e-250, 1e100], [1, 1e-280]), [0, 1e70], "large ratio");
Check(Run([1e-310, 2], [1, 0.006]), [0, 1.2e308], "subnormal base");
Check(Run([double.MaxValue, -double.MaxValue], [1, 10]), [0, -20], "extreme change");
Check(Run([1e-300, 1e200], [1, 0]), [0, 0], "zero times extreme ratio");
Check(Run([10, 11, 10], [5, 10]), [0, 1, double.NaN], "missing volume");
Check(Run([1, 2, 4, 8, 4], [1, 1e308, 1e308, 2, 2]), [0, 1e308, double.NaN, 2, 1], "sum overflow");
foreach (var gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    Check(Run([10, 11, gap, 10, 11, 12], [5, 10, 20, 20, 40, 55]),
          [0, 1, double.NaN, double.NaN, 4, 9], "price gap");
    Check(Run([10, 11, 12, 10, 11, 12], [5, 10, gap, 12, 40, 55]),
          [0, 1, double.NaN, -2, 2, 7], "volume gap");
    Check(Run([10, gap, 12, 13, 15], [1, 1, 10, 1, 8], 2),
          [0, 0, 2, double.NaN, 2], "only the two closes");
}

void Verify(double[] prices, double[] volumes, bool prefixes)
{
    var saved = (double[])prices.Clone();
    var qty = (double[])volumes.Clone();
    for (int n = 1; n <= 20; n++)
    {
        var line = Run(prices, volumes, n);
        var reference = new double[prices.Length];
        decimal total = 0;
        for (int i = n; i < prices.Length; i++)
        {
            total += ((decimal)prices[i] / (decimal)prices[i - n] - 1) * (decimal)volumes[i];
            reference[i] = (double)total;
        }
        Check(line, reference, "decimal " + n);
        if (!prefixes) continue;
        for (int j = 1; j <= prices.Length; j++)
            Check(Run(prices[..j], volumes[..j], n), line.Take(j).ToArray(), "prefix", 0);
    }
    Check(Run(prices, volumes, 0), Run(prices, volumes), "clamp low", 0);
    Check(Run(prices, volumes, 21), Run(prices, volumes, 20), "clamp high", 0);
    if (!saved.SequenceEqual(prices) || !qty.SequenceEqual(volumes)) throw new Exception("input changed");
}

var v = Enumerable.Range(0, 121).Select(i => (double)(i % 7)).ToArray();
Verify(Enumerable.Repeat(50d, v.Length).ToArray(), v, false);
Verify(Enumerable.Range(0, v.Length).Select(i => i == 22 ? 120d : 80 + i % 11).ToArray(), v, true);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = file.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    Verify(bars.Select(b => b.GetProperty("close").GetDouble()).ToArray(),
           bars.Select(b => b.GetProperty("volume").GetDouble()).ToArray(), false);
}
Console.WriteLine($"PVT: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public double[] Closes = [];
    public double[] Volumes = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_ClosePrices" => Closes,
        "get_Volumes" => Volumes,
        _ => throw new NotSupportedException(method?.Name)
    };
}
