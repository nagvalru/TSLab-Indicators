using System.Numerics;
using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

static double[] Run(double[] x, int period = 10, int depth = 10) =>
    new NEMA { NemaPeriod = period, NemaDepth = depth }.Execute(x).ToArray();

void Compare(double[] actual, IList<double> expected, string why, double tolerance = 1e-8)
{
    Check(actual.Length == expected.Count, why + " length");
    for (int i = 0; i < actual.Length; i++)
    {
        bool ok = double.IsNaN(expected[i]) ? double.IsNaN(actual[i]) :
            Math.Abs(expected[i] - actual[i]) <= tolerance;
        if (!ok) throw new Exception($"{why} bar {i}: {actual[i]:R} vs {expected[i]:R}");
        checks++;
    }
}

// Independent fixed-point reference. Build successive EMAs of x, then use
// exact integer binomial coefficients. Input samples are integral here.
static double[][] Direct(int[] x, int period)
{
    BigInteger scale = BigInteger.Pow(10, 55);
    var stage = x.Select(a => a * scale).ToArray();
    var layers = new List<BigInteger[]>();
    var results = new double[50][];
    for (int d = 1; d <= 50; d++)
    {
        var next = new BigInteger[x.Length];
        next[0] = stage[0];
        for (int i = 1; i < x.Length; i++)
            next[i] = ((period - 1) * next[i - 1] + 2 * stage[i]) / (period + 1);
        layers.Add(next);
        stage = next;
        var sum = new BigInteger[x.Length];
        BigInteger coeff = 1;
        for (int k = 1; k <= d; k++)
        {
            coeff = coeff * (d - k + 1) / k;
            BigInteger term = (k % 2 == 1) ? coeff : -coeff;
            for (int i = 0; i < x.Length; i++) sum[i] += term * layers[k - 1][i];
        }
        results[d - 1] = sum.Select(a => (double)a / (double)scale).ToArray();
    }
    return results;
}

Check(new NEMA().NemaPeriod == 10 && new NEMA().NemaDepth == 10, "defaults");
Compare(Run([]), [], "empty");
Compare(Run([100, 110], 3, 1), [100, 105], "do not re-seed the second bar");
Compare(Run([100, 110], 3, 2), [100, 107.5], "DEMA");
Compare(Run([100, 110], 3, 3), [100, 108.75], "TEMA");
double max = double.MaxValue;
Compare(Run([-max, max], 3, 1), [-max, 0], "opposite extremes", 0);
foreach (int d in new[] { 1, 2, 3, 10, 30, 40, 49, 50 })
{
    foreach (double v in new[] { 0, 100, -23.5, max, -max })
    {
        var flat = Enumerable.Repeat(v, 120).ToArray();
        Compare(Run(flat, 10, d), flat, $"flat {d}", 0);
    }
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var fresh = Run([5, 6, 8], 10, d);
        Compare(Run([1, 1, gap, 5, 6, 8], 10, d), [1, 1, double.NaN, .. fresh], "restart", 0);
    }
}
int[] series = [100, 110, 110, 107, 0, -180, 90, 54, 60, 1100, 3, -95, 4, 5,
    .. Enumerable.Range(1, 98).Select(i => (i * 193) % 521 - 60)];
var x = series.Select(v => (double)v).ToArray();
for (int n = 1; n <= 50; n++)
{
    var expected = Direct(series, n);
    for (int depth = 1; depth <= 50; depth++)
    {
        var y = Run(x, n, depth);
        Compare(y, expected[depth - 1], $"period {n} depth {depth}");
        foreach (int k in new[] { 1, 2, 3, 10, 49, 50, x.Length - 1 })
            Compare(Run(x[..k], n, depth), y[..k], $"prefix {n}/{depth}", 0);
        if (n == 1) Compare(y, x, "identity", 0);
    }
}
Check(!Run(x, 50, 49).SequenceEqual(Run(x, 50, 50)), "depth 50 must be distinct");
Compare(Run(x, int.MaxValue, int.MaxValue), Run(x, 50, 50), "upper boundary", 0);
Compare(Run(x, int.MinValue, int.MinValue), x, "lower boundary", 0);

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = file.RootElement.GetProperty("Src").EnumerateArray().Select(e => e.GetProperty("close").GetDouble()).ToArray();
    for (int n = 1; n <= 50; n++)
    {
        Compare(Run(close, n, 1), new EMA { Period = n }.Execute(close), "native EMA");
        Compare(Run(close, n, 2), new DEMA { Period = n }.Execute(close), "native DEMA");
        Compare(Run(close, n, 3), new TEMA { Period = n }.Execute(close), "native TEMA");
    }
    Console.WriteLine($"{close.Length * 150} comparisons to native EMA, DEMA, TEMA.");
}
Console.WriteLine($"NEMA: {checks} checks passed.");
