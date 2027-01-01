using TSLabIndicators;

var block = new EhlersDecyclerOscillator();
Check(block.FastPeriod == 30 && block.SlowPeriod == 60, "Defaults");
Check(block.Execute(Array.Empty<double>()).Count == 0, "Empty input");
try { block.Execute(null!); throw new Exception("Null input"); }
catch (ArgumentNullException) { }
foreach (var (fast, slow) in new[] { (1, 2), (2, 2), (3, 2), (2, int.MinValue) })
{
    var invalid = new EhlersDecyclerOscillator { FastPeriod = fast, SlowPeriod = slow };
    try { invalid.Execute([1, 2]); throw new Exception("Invalid periods"); }
    catch (ArgumentOutOfRangeException) { }
}
foreach (double sign in new[] { -1d, 1d })
{
    foreach (double x in new[] { 0, Math.BitDecrement(1e-12), 1e-12 })
        Check(block.Execute([1, 1, sign * x])[2] == 0, "Threshold");
    double next = sign * Math.BitIncrement(1e-12);
    Check(Math.Abs(block.Execute([1, 1, next])[2] * next + 6.318350266375) < 1e-9, "Outside threshold");
}

var step = block.Execute([1, 1, 9]);
Check(Math.Abs(step[2] - 5.61631134788918) < 1e-12, "Spread sign and percent scale");
foreach (double scale in new[] { 1e307, -1e307, 1e-6 })
    Check(Math.Abs(block.Execute([scale, scale, 9 * scale])[2] - step[2]) < 1e-12, "Scale");
Check(block.Execute([1e308, 1e308, 1e308, 1e308]).All(x => x == 0), "Overflow");
Check(block.Execute([1, 1, 0, 3]).SequenceEqual(block.Execute([1, 1, double.NaN, 3])), "NaN");
var restored = block.Execute([1, 1, 0, 3]);
Check(restored[2] == 0 && restored[3] != 0, "State after zero");

var input = Enumerable.Range(0, 450).Select(i => 110000.0 + (i * 13 % 47) - i / 4.0).ToArray();
double maxError = 0;
var pairs = Enumerable.Range(2, 199).Select(p => (p, p + 1)).Concat(
    new[] { (30, 60), (2, 201), (30, 61), (31, 60), (250, 500), (30, int.MaxValue) });
foreach (var (fast, slow) in pairs)
{
    block.FastPeriod = fast;
    block.SlowPeriod = slow;
    foreach (var x in new[] { input, new double[] { 1, 1, 2, 1, 1, 1 },
        new double[] { double.NaN, 1, 2, double.NaN, -2, 0, 2.5 } })
    {
        var actual = block.Execute(x);
        var f = Reference(x, fast);
        var s = Reference(x, slow);
        var fLine = new EhlersDecycler { Period = fast }.Execute(x);
        var sLine = new EhlersDecycler { Period = slow }.Execute(x);
        for (int i = 0; i < x.Length; i++)
        {
            bool valid = Math.Abs(x[i]) > 1e-12;
            double target = valid ? (double)(100 * (f[i] - s[i]) / (decimal)x[i]) : 0;
            double comparison = valid ? 100 * (fLine[i] - sLine[i]) / x[i] : 0;
            double error = Math.Abs(actual[i] - target);
            maxError = Math.Max(maxError, error);
            Check(error < 1e-8, $"Reference at {fast}/{slow}, bar {i}");
            Check(Math.Abs(actual[i] - comparison) < 1e-8, "Two Decycler lines");
        }
    }
    Check(block.Execute([-1, 1, 3, 5, 7]).All(x => x == 0), "Linear ramp");
    var full = block.Execute(input);
    foreach (int n in new[] { 1, 2, 3, 90, 449 })
        Check(block.Execute(input[..n]).SequenceEqual(full.Take(n)), "Prefix changed");
}
Console.WriteLine($"Decycler Spread passed {pairs.Count()} period pairs. Maximum absolute error {maxError:G6}.");

static decimal[] Reference(double[] values, int period)
{
    var x = values.Select(v => double.IsNaN(v) ? 0m : (decimal)v).ToArray();
    decimal angle = 0.707m * 2 * 3.141592653589793238462643383m / period;
    decimal c = 1, s = angle, dc = c, ds = s;
    for (int i = 2; i <= 42; i += 2)
    {
        dc *= -angle * angle / (i * (i - 1));
        ds *= -angle * angle / (i * (i + 1));
        c += dc;
        s += ds;
    }
    decimal alpha = (c + s - 1) / c;
    var hp = new decimal[x.Length];
    for (int i = 2; i < x.Length; i++)
        hp[i] = (1 - alpha / 2) * (1 - alpha / 2) * (x[i] - 2 * x[i-1] + x[i-2])
              + 2 * (1 - alpha) * hp[i-1] - (1 - alpha) * (1 - alpha) * hp[i-2];
    return x.Select((v, i) => v - hp[i]).ToArray();
}

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}
