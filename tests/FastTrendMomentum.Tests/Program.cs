using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-10)
    => Require(Math.Abs(a - b) <= eps, $"Expected {b:R}, got {a:R}");

var f = new FastTrendMomentum();
Require(typeof(FastTrendMomentum).GetProperties().Length == 0, "No settings");
try { f.Execute(null!); throw new Exception("null accepted"); }
catch (ArgumentNullException) { }

var rng = new Random(710);
double[] prices = Enumerable.Range(0, 620).Select(i => 48000 + rng.NextDouble() * 200).ToArray();
double[] original = prices.ToArray();
var result = f.Execute(Array.AsReadOnly(prices));
Require(result.Count == prices.Length && result.Take(44).SequenceEqual(prices.Take(44)), "warm-up");
Require(!ReferenceEquals(prices, result) && prices.SequenceEqual(original), "input mutated");
for (int n = 0; n <= prices.Length; ++n)
    Require(result.Take(n).SequenceEqual(f.Execute(prices[..n])), $"prefix {n}");

// Independent reference kernel. The other term is the separately tested FATL.
double[] reference = [
    -0.0025097319, 0.0513007762, 0.1142800493, 0.169934286,
    0.2025269304, 0.2025269304, 0.169934286, 0.1142800493,
    0.0513007762, -0.0025097319, -0.0353166244, -0.0433375629,
    -0.0311244617, -0.0088618137, 0.0120580088, 0.0233183633,
    0.0221931304, 0.0115769653, -0.0022157966, -0.0126536111,
    -0.0157416029, -0.011339583, -0.002590561, 0.0059521459,
    0.0105212252, 0.0096970755, 0.0046585685, -0.001707923,
    -0.0063513565, -0.007453935, -0.0050439973, -0.0007459678,
    0.0032271474, 0.0051357867, 0.0044454862, 0.0018784961,
    -0.0011065767, -0.0031162862, -0.0033443253, -0.0022163335,
    0.0002573669, 0.000365079, 0.0060440751, 0.0018747783,
];
var fatl = new FastAdaptiveTrendLine().Execute(prices);
for (int i = 44; i < prices.Length; i++)
{
    double b = reference.Select((v, k) => v * prices[i - k]).Aggregate(0d, (s, x) => s + x);
    Require(result[i] == fatl[i] - b, $"order {i}");
}
double[] flat = Enumerable.Repeat(50000d, 170).ToArray();
var residual = f.Execute(flat);
Near(residual[44], -4.999994416721165E-06, 1e-14);
Require(residual.Skip(44).All(x => x == residual[44]), "constant residual");
var step = f.Execute(Enumerable.Range(0, 151).Select(i => i < 80 ? 50d : 60d).ToArray());
Near(step[80], 4.385506764);
Require(step[86] > 0 && step[87] < 0 && step[91] > 0, "reversal after step");
var impulse = f.Execute(Enumerable.Range(0, 151).Select(i => i == 80 ? 1d : 0d).ToList());
Near(impulse[80], 0.4385506769);
Near(impulse[123], -0.0018747783);
Require(impulse[124] == 0, "lag 44");
foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] broken = prices.ToArray();
    broken[0] = broken[130] = missing;
    var y = f.Execute(broken);
    for (int i = 0; i < broken.Length; i++)
        Require(i == 0 || (i >= 130 && i < 174) ? double.IsNaN(y[i]) : result[i] == y[i], $"gap {i}");
}
var huge = f.Execute(Enumerable.Repeat(double.MaxValue, 50).ToArray());
Near(huge[^1] / double.MaxValue, -1e-10, 4e-15);
var extended = prices.Select(v => v / 50000 * double.MaxValue).ToArray();
var scaled = f.Execute(extended);
for (int i = 44; i < scaled.Count; i++)
    Near(scaled[i] / double.MaxValue, result[i] / 50000, 4e-15);
Require(result.SequenceEqual(f.Execute(prices)), "history reused");
Console.WriteLine("FTLM OK: 621 prefixes, all weights, short series, flat residual, steps, impulse, gaps, overflow and repeatability.");
