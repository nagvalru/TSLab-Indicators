using System.Numerics;
using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
var defaults = new ErrorCorrectingEma();
if (defaults.Length != 20 || defaults.GainLimit != 50 || defaults.Execute(null!).Count != 0)
    throw new Exception("Defaults or null input");

// Enumerate every allowed gain. Compare errors before rounding the price
// level. Using a common multiplier keeps a tie independent of the quote.
static double[] Enumerate(double[] source, int period, int limit)
{
    var expected = new double[source.Length];
    decimal ema = 0, prev = 0;
    bool seed = true;
    for (int i = 0; i < source.Length; ++i)
    {
        if (!double.IsFinite(source[i]))
        {
            expected[i] = double.NaN;
            seed = true;
            continue;
        }
        decimal x = (decimal)source[i];
        if (seed) ema = prev = x;
        else
        {
            ema = (2 * x + (period - 1) * ema) / (period + 1);
            decimal pricePart = 10 * ema + 5 * (period - 1) * prev;
            decimal divisor = 5 * (period + 1);
            decimal best = decimal.MaxValue, chosen = 0;
            for (int k = -limit; k <= limit; k++)
            {
                decimal candidate = pricePart + k * (x - prev);
                decimal error = Math.Abs(x * divisor - candidate);
                if (error < best) { best = error; chosen = candidate; }
            }
            prev = chosen / divisor;
        }
        expected[i] = (double)prev;
        seed = false;
    }
    return expected;
}

// On extended price plateaus even decimal arithmetic can change a later
// gain. Use exact fractions for the two price levels on these integer series.
static double[] Steps(double[] x, int n, int limit)
{
    BigInteger ma = (int)x[0], ec = ma, den = 1;
    var y = new double[x.Length];
    y[0] = x[0];
    for (int i = 1; i < x.Length; ++i)
    {
        var price = (int)x[i] * den;
        ma = (2 * price + (n - 1) * ma);
        var next = 10 * ma + 5 * (n - 1) * ec * (n + 1);
        var stride = (price - ec) * (n + 1);
        int multiplier = 5 * (n + 1) * (n + 1);
        var reference = price * multiplier;
        next -= limit * stride;
        ec = next;
        for (int k = -limit + 1; k <= limit; k++)
        {
            next += stride;
            if (BigInteger.Abs(next - reference) < BigInteger.Abs(ec - reference)) ec = next;
        }
        ma *= 5 * (n + 1);
        den *= multiplier;
        y[i] = (double)((ec << 64) / den) / 18446744073709551616.0;
    }
    return y;
}

void Check(int period, int limit, double[] x, double[]? expected = null, double tolerance = 0)
{
    var f = new ErrorCorrectingEma { Length = period, GainLimit = limit };
    var copy = x.ToArray();
    var y = f.Execute(x);
    if (expected is null)
    {
        expected = Enumerate(x, period, limit);
        tolerance = x.Any(v => Math.Abs(v) >= 1e6) ? 2e-8 : 1e-8;
    }
    if (y.Count != x.Length || y.Count != expected.Length || !x.SequenceEqual(copy))
        throw new Exception("Length or input mutation");
    for (int i = 0; i < x.Length; ++i)
    {
        if (!y[i].Equals(expected[i]) &&
            !(double.IsFinite(y[i]) && double.IsFinite(expected[i]) && Math.Abs(y[i] - expected[i]) <= tolerance))
            throw new Exception($"Length={period} GainLimit={limit} bar {i}: expected {expected[i]:R} got {y[i]:R}");
        checks++;
    }
}

Check(20, 50, []);
Check(20, 50, [27], [27]);
Check(20, 50, [0, 441], [0, 214], 1e-12);
Check(20, 50, [0, 4410000], [0, 2140000], 1e-9);
Check(20, 50, [0, -4410000], [0, -2140000], 1e-9);
Check(7, 50, [0, 160, double.NaN, 0, -160], [0, 158, double.NaN, 0, -158]);
Check(1, 1, [1e30, 0.125, -1.1], [1e30, 0.125, -1.1]);
Check(3, 50, [0, 100, 100], [0, 100, 87.5]);
Check(3, 50, [1, double.PositiveInfinity, 4, double.NegativeInfinity, -2],
             [1, double.NaN, 4, double.NaN, -2]);
Check(20, 50, [0, 4.41e307], [0, 2.14e307], 5e291);
var flat = Enumerable.Repeat(50_123.4, 124).ToArray();
double[] sample = [0, 1, 0, -1, 123, 123, -1, 25.56, 0.2, 0.3, double.NaN, -500, 30000000, -700000, 25000000, 50];
for (int p = 1; p <= 100; ++p)
{
    Check(p, 50, flat, flat);
    for (int g = 1; g <= 100; ++g)
        Check(p, g, sample);
}
Check(7, 50, [50365, 50275.6], [50365, 50276.7175], 1e-10);
var steps = Enumerable.Range(0, 420).Select(i => i % 35 < 15 ? 100.0 : 260.0).ToArray();
foreach (var (n, g) in new[] { (2, 50), (3, 100), (5, 100), (7, 100), (20, 50), (50, 100) })
{
    var ideal = Steps(steps, n, g);
    Check(n, g, steps, ideal, 1e-8);
    foreach (int power in new[] { -850, -36, 36, 850 })
    {
        double scale = Math.ScaleB(1, power);
        Check(n, g, steps.Select(z => -scale * z).ToArray(),
            ideal.Select(z => -scale * z).ToArray(), 1e-8 * scale);
    }
    var allSteps = new ErrorCorrectingEma { Length = n, GainLimit = g }.Execute(steps);
    foreach (int count in new[] { 18, 30, 60, 110, 150, 300, 410 })
        Check(n, g, steps[..count], allSteps.Take(count).ToArray());
}
Check(20, 50, [0, -4.41e307], [0, -2.14e307], 5e291);
var rng = new Random(118);
var noise = Enumerable.Range(0, 512).Select(i => i % 151 == 0 ? double.NaN : rng.Next(-2000000, 13000000)).ToArray();
foreach (var data in args.Length == 0 ? new[] { noise } : new[] { noise, ReadQuotes(args[0]) })
{
    for (int p = 1; p <= 100; p++)
    {
        foreach (int g in new[] { 1, 5, 23, 50, 77, 100 }) Check(p, g, data);
        Check(20, p, data);
    }
    var all = defaults.Execute(data);
    foreach (int n in new[] { 1, 2, 3, 10, 20, 41, 150, 151, 152, 399, data.Length - 1 })
        Check(20, 50, data[..n], all.Take(n).ToArray());
}
Console.WriteLine($"ErrorCorrectingEma: {checks} values checked.");

static double[] ReadQuotes(string path)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(path));
    return json.RootElement.GetProperty("Src").EnumerateArray().Select(e => e.GetProperty("close").GetDouble()).ToArray();
}
