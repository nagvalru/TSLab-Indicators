using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-10)
    => Require(Math.Abs(a - b) <= eps, $"Expected {b:R}, got {a:R}");

var pair = new TrendLineMomentum();
var single = new FastTrendMomentum();
var slow = new AdaptiveTrendLine { DrawSATL = true };
Require(!pair.DrawSTLM && typeof(TrendLineMomentum).GetProperties().Single().Name == "DrawSTLM", "defaults");
var rng = new Random(7102);
var prices = Enumerable.Range(0, 620).Select(i => 48000 + rng.NextDouble() * 200).ToArray();
double[] original = prices.ToArray();
var fast = single.Execute(prices);
var trend = slow.Execute(prices);
double[] reference = [
    -0.0074151919, -0.0060698985, -0.0044979052, -0.0027054278,
    -0.0007031702, 0.0014951741, 0.0038713513, 0.0064043271,
    0.0090702334, 0.0118431116, 0.0146922652, 0.0175884606,
    0.0204976517, 0.0233865835, 0.0262218588, 0.0289681736,
    0.0315922931, 0.0340614696, 0.0363444061, 0.0384120882,
    0.0402373884, 0.0417969735, 0.0430701377, 0.0440399188,
    0.0446941124, 0.04502301, 0.04502301, 0.0446941124,
    0.0440399188, 0.0430701377, 0.0417969735, 0.0402373884,
    0.0384120882, 0.0363444061, 0.0340614696, 0.0315922931,
    0.0289681736, 0.0262218588, 0.0233865835, 0.0204976517,
    0.0175884606, 0.0146922652, 0.0118431116, 0.0090702334,
    0.0064043271, 0.0038713513, 0.0014951741, -0.0007031702,
    -0.0027054278, -0.0044979052, -0.0060698985, -0.0074151919,
    -0.0085278517, -0.0094111161, -0.0100658241, -0.0104994302,
    -0.0107227904, -0.010745028, -0.0105824763, -0.0102517019,
    -0.0097708805, -0.0091581551, -0.0084345004, -0.0076214397,
    -0.0067401718, -0.0058083144, -0.0048528295, -0.0038816271,
    -0.0029244713, -0.0019911267, -0.0010974211, -0.0002535559,
    0.0005231953, 0.0012297491, 0.0018539149, 0.0023994354,
    0.0028490136, 0.0032221429, 0.0034936183, 0.0036818974,
    0.0038037944, 0.0038338964, 0.003797535, 0.0036986051,
    0.003552132, 0.0033559226, 0.0031224409, 0.0028550092,
    0.0025688349, 0.0022682355, 0.0073925495,
];
foreach (bool useSlow in new[] { false, true, false })
{
    pair.DrawSTLM = useSlow;
    try { pair.Execute(null!); throw new Exception("null accepted"); }
    catch (ArgumentNullException) { }
    var result = pair.Execute(Array.AsReadOnly(prices));
    Require(result.Count == prices.Length && result.Take(90).All(v => v == 0), "warm-up");
    Require(!ReferenceEquals(prices, result) && prices.SequenceEqual(original), "input mutated");
    for (int n = 0; n <= prices.Length; ++n)
        Require(result.Take(n).SequenceEqual(pair.Execute(prices[..n])), $"prefix {n}");
    for (int i = 90; i < prices.Length; i++)
    {
        double b = reference.Select((v, k) => v * prices[i - k]).Aggregate(0d, (s, x) => s + x);
        Require(result[i] == (useSlow ? trend[i] - b : fast[i]), $"order {i}");
    }
    var flat = pair.Execute(Enumerable.Repeat(50000d, 170).ToArray());
    Near(flat[90], useSlow ? -1.4999975974205881E-05 : -4.999994416721165E-06, 1e-14);
    Require(flat.Skip(90).All(x => x == flat[90]), "constant residual");
    var ramp = pair.Execute(Enumerable.Range(0, 200).Select(i => (double)i).ToArray());
    Near(ramp[90], useSlow ? 19.85279208120005 : 3.485765771);
    int window = useSlow ? 91 : 44;
    var impulse = pair.Execute(Enumerable.Range(0, 320).Select(i => i == 115 ? 1d : 0d).ToList());
    Near(impulse[115], useSlow ? 0.1057014093 : 0.4385506769);
    Near(impulse[114 + window], useSlow ? -0.0073925495 : -0.0018747783);
    Require(impulse[115 + window] == 0, "expired impulse");
    var first = new double[91];
    first[0] = 1;
    Near(pair.Execute(first)[90], useSlow ? -0.0073925495 : 0);
    foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        double[] broken = prices.ToArray();
        broken[0] = broken[130] = missing;
        var y = pair.Execute(broken);
        for (int i = 0; i < broken.Length; i++)
            Require((useSlow && i == 90) || (i >= 130 && i < 130 + window)
                ? double.IsNaN(y[i]) : result[i] == y[i], $"gap {i}");
    }
    var huge = pair.Execute(Enumerable.Repeat(double.MaxValue, 100).ToArray());
    Near(huge[^1] / double.MaxValue, useSlow ? -3e-10 : -1e-10, 4e-15);
    var scaled = pair.Execute(prices.Select(v => v / 50000 * double.MaxValue).ToArray());
    for (int i = 90; i < scaled.Count; i++)
        Near(scaled[i] / double.MaxValue, result[i] / 50000, 5e-15);
    Require(result.SequenceEqual(pair.Execute(prices)), "history reused");
}
Require(fast.SequenceEqual(single.Execute(prices)) && fast.Take(44).SequenceEqual(prices.Take(44)), "standalone FTLM");
Console.WriteLine("FTLM/STLM OK: 621 prefixes per mode, weights, defaults, switch, short inputs, residual, ramp, impulse, gaps, overflow and repeatability.");
