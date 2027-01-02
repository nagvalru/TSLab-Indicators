using TSLabIndicators;

var block = new EhlersSuperPassbandFilter();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(block.FastPeriod == 20 && block.SlowPeriod == 40, "default periods");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }
IList<double> Run(double[] x, int f = 20, int s = 40)
{
    block.FastPeriod = f;
    block.SlowPeriod = s;
    var y = block.Execute(x);
    Check(y.Count == x.Length, "length");
    return y;
}
foreach (var (fast, slow) in new[] { (-1, 4), (0, 40), (1, 20), (2, 40), (3, 3), (3, 0), (20, 19), (20, 20) })
{
    try { Run([], fast, slow); throw new Exception("period order or stability"); }
    catch (ArgumentOutOfRangeException e)
    {
        Check(e.ParamName == (fast < 3 ? "FastPeriod" : "SlowPeriod"), "invalid parameter");
    }
}
Check(Run([]).Count == 0, "empty");
Check(Run([double.NaN])[0] == 0, "initial NaN");
Check(Run([1, 2, 2])[1] == .125, "unit step");
Check(Run([1, 2, 2])[2] == .203125, "second step");
Check(Run([1, double.NaN, 2]).SequenceEqual(Run([1, 0, 2])), "missing");
Check(Run([double.NaN, 1, 1]).SequenceEqual(Run([0, 1, 1])), "missing seed");

// The independent reference smooths actual levels in decimal. Inputs for
// this check are small integers so conversion to decimal is lossless.
void Compare(double[] x, int fast, int slow)
{
    var y = Run(x, fast, slow);
    decimal a = (decimal)x[0], b = a;
    for (int i = 0; i < x.Length; ++i)
    {
        decimal p = double.IsNaN(x[i]) ? 0m : (decimal)x[i];
        a += (p - a) * 5 / fast;
        b += (p - b) * 5 / slow;
        double expected = (double)(a - b);
        double error = Math.Abs(y[i] - expected);
        maxError = Math.Max(maxError, error);
        Check(error < 1e-9, $"bar {i}, {fast}/{slow}: {expected:R} vs {y[i]:R}");
    }
}
var rng = new Random(461);
double[] prices = Enumerable.Range(0, 600).Select(i => (double)rng.Next(80000, 83500)).ToArray();
double[] signed = Enumerable.Range(0, 600).Select(i => i % 23 == 1 ? double.NaN : rng.Next(-7, 8)).ToArray();
foreach (int f in new[] { 3, 4, 5, 6, 19, 20, 21, 29, 100, 199, 200 })
foreach (int s in new[] { 4, 5, 6, 8, 20, 21, 30, 39, 40, 41, 100, 199, 200, 201 })
{
    if (s <= f) continue;
    Compare(prices, f, s);
    Compare(signed, f, s);
    foreach (double value in new[] { 0d, 100d, -.3, double.MaxValue, -double.MaxValue, double.Epsilon })
        Check(Run(Enumerable.Repeat(value, 200).ToArray(), f, s).All(v => v == 0), "constant");
    var normal = Run(prices, f, s);
    Check(normal.SequenceEqual(Run(prices.Select(v => v + 1048576).ToArray(), f, s)), "constant offset");
    Check(normal.SequenceEqual(Run([..prices, double.MaxValue, double.Epsilon], f, s).Take(prices.Length)), "prefix");
}
double[] step = [..new double[12], ..Enumerable.Repeat(1d, 308)];
Check(Math.Abs(Run(step, 3, 4).Last()) < 1e-53, "alternating decay");
Check(Math.Abs(Run(step).Last()) < 2e-18, "decay");
Check(Run(step, 5, 6)[12] == 1d / 6, "fast pole zero");
double tiny = Run([0, 1], int.MaxValue - 1, int.MaxValue)[1];
Check(tiny > 1.0842e-18 && tiny < 1.0843e-18, "adjacent long periods");
Check(Run([1, Math.BitIncrement(1d)])[1] > 0 && Run([1, Math.BitDecrement(1d)])[1] < 0, "neighbor");
Check(Run([0, 8 * double.Epsilon])[1] == double.Epsilon, "subnormal");
foreach (int k in new[] { -1010, -941, 0, 920, 1000 })
{
    var scaled = Run(prices.Select(v => Math.ScaleB(v, k)).ToArray());
    Check(scaled.SequenceEqual(Run(prices).Select(v => Math.ScaleB(v, k))), "scale");
}
double max = double.MaxValue;
Check(Run([-max, max])[1] == max / 4, "large change");
var extreme = Run([-max, max, max, max], 3, 40);
Check(double.IsPositiveInfinity(extreme[1]) && double.IsFinite(extreme[2]), "recover");
Check(Run([..prices, ..Enumerable.Repeat(80000d, 75000)]).Skip(74000).All(v => Math.Abs(v) < 1e-290), "long tail");
Console.WriteLine($"Ehlers Super Passband Filter passed {checks} checks. Maximum absolute error {maxError:G8}.");
