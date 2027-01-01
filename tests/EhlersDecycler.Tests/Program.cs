using TSLabIndicators;

var block = new EhlersDecycler();
Check(block.Period == 60, "Default");
Check(block.Execute(Array.Empty<double>()).Count == 0, "Empty input");
try { block.Execute(null!); throw new Exception("Null input"); }
catch (ArgumentNullException) { }
foreach (var period in new[] { int.MinValue, 0, 1 })
{
    block.Period = period;
    try { block.Execute([1, 2]); throw new Exception("Invalid period"); }
    catch (ArgumentOutOfRangeException) { }
}

var input = Enumerable.Range(0, 450).Select(i => 110000.0 + (i * 13 % 47) - i / 4.0).ToArray();
double maxError = 0;
foreach (int period in Enumerable.Range(2, 199).Append(500).Append(int.MaxValue))
{
    block.Period = period;
    foreach (var x in new[] { input, new double[] { 1, 0, 0, 0, 0, 0 },
        new double[] { double.NaN, 1, 2, double.NaN, -2, 0, 2.5 } })
    {
        var actual = block.Execute(x);
        var expected = Reference(x, period);
        for (int i = 0; i < x.Length; i++)
        {
            var error = Math.Abs(actual[i] - expected[i]);
            maxError = Math.Max(maxError, error);
            Check(error < 1e-8, $"Reference at period {period}, bar {i}");
        }
    }
    foreach (double value in new[] { 0, 75, 1e308, -double.MaxValue, double.Epsilon })
        Check(block.Execute(Enumerable.Repeat(value, 16).ToArray()).All(v => v == value), "Constant");
    double[] ramp = [-1, 1, 3, 5, 7, 9];
    Check(block.Execute(ramp).SequenceEqual(ramp), "Linear ramp");
    double[] extremes = [0, 0, 1e308, -1e308, 1e308, -1e308, 0];
    var scaled = block.Execute(extremes.Select(v => v / 1e308).ToArray());
    var large = block.Execute(extremes);
    for (int i = 0; i < large.Count; i++)
        Check(Math.Abs(large[i] / 1e308 - scaled[i]) < 1e-13, "Large input");
    var full = block.Execute(input);
    foreach (int n in new[] { 1, 2, 3, 90, 449 })
        Check(block.Execute(input[..n]).SequenceEqual(full.Take(n)), "Prefix changed");
}
Console.WriteLine($"Ehlers Decycler passed 201 periods. Maximum absolute error {maxError:G6}.");

static double[] Reference(double[] values, int period)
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
    return x.Select((v, i) => (double)(v - hp[i])).ToArray();
}

static void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
}
