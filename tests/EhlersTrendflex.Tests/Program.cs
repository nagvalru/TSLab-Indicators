using TSLabIndicators;

var block = new EhlersTrendflex();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(block.Period == 20, "Default");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }
foreach (int n in new[] { -1, 0, 1 })
{
    block.Period = n;
    try { block.Execute([]); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
static double[] Expected(double[] x, int n)
{
    // Direct mean of the previous smoothed values in decimal arithmetic, independently
    // of the first differences and the two partial sums in the handler.
    double theta = Math.Sqrt(2) * Math.PI / (n / 2.0);
    decimal b = (decimal)(2 * Math.Exp(-theta) * Math.Cos(theta));
    decimal a2 = (decimal)Math.Exp(-2 * theta);
    var f = Array.ConvertAll(x, v => (decimal)v);
    var y = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    double ms = 0;
    for (int i = 2; i < x.Length; i++)
    {
        f[i] = (1 - b + a2) * ((decimal)x[i] + (decimal)x[i - 1]) / 2
             + b * f[i - 1] - a2 * f[i - 2];
        if (i < n) continue;
        decimal total = 0;
        for (int j = 1; j <= n; ++j)
            total += f[i] - f[i - j];
        double d = (double)(total / n);
        ms = .04 * d * d + .96 * ms;
        y[i] = ms == 0 ? 0 : d / Math.Sqrt(ms);
    }
    return y;
}
void Verify(double[] input, int n)
{
    block.Period = n;
    var copy = input.ToArray();
    var y = block.Execute(input);
    Check(copy.SequenceEqual(input) && y.Count == input.Length, "source");
    var expected = Expected(input, n);
    for (int i = 0; i < input.Length; i++)
    {
        if (i < n) { Check(double.IsNaN(y[i]), "warmup"); continue; }
        double error = Math.Abs(y[i] - expected[i]);
        maxError = Math.Max(maxError, error);
        Check(error < 2e-9 && Math.Abs(y[i]) <= 5, $"N={n} bar={i} error={error:G17}");
    }
    foreach (int length in new[] { 0, 1, n - 1, n, n + 1, n + 2, 2 * n, 3 * n, 550 })
        Check(block.Execute(input.Take(length).ToArray()).SequenceEqual(y.Take(length)), "append");
}
var random = new Random(463);
var x = Enumerable.Range(0, 2200).Select(i => random.Next(-900000, 900000) / 8d).ToArray();
foreach (int n in new[] { 2, 3, 4, 5, 7, 9, 19, 20, 21, 33, 99, 199, 200, 201, 503 })
{
    Verify(x, n);
    foreach (double value in new[] { 0.0, 100, -1, .1, double.MaxValue, double.Epsilon })
        Check(block.Execute(Enumerable.Repeat(value, n + 80).ToArray()).Skip(n).All(v => v == 0), "flat");
    double[] flat = Enumerable.Repeat(100.0, n + 31).ToArray();
    foreach (var (price, expected) in new[] { (Math.BitDecrement(100), -5), (100d, 0), (Math.BitIncrement(100), 5) })
    {
        flat[^1] = price;
        Check(block.Execute(flat).Last() == expected, "adjacent");
    }
}
block.Period = 20;
Verify(Enumerable.Range(0, 192).Select(i => (double)i).ToArray(), 20);
var step = Enumerable.Range(0, 192).Select(i => i < 80 ? 0d : 1d).ToArray();
Verify(step, 20);
var normal = block.Execute(step);
Check(normal[80] == 5 && Math.Abs(normal[86] - 2.35248114) < 1e-6, "step");
foreach (int p in new[] { -1074, -1020, -800, -400, 400, 800, 1023 })
    Check(normal.SequenceEqual(block.Execute(step.Select(v => Math.ScaleB(v, p)).ToArray())), "scale");
var spike = new double[192];
spike[80] = 1;
Verify(spike, 20);
Check(Math.Abs(block.Execute(spike)[86] + .46565) < 1e-5, "impulse sign");
foreach (double scale in new[] { 1e-9, 1e200 })
    Check(Math.Abs(block.Execute(step.Select(v => v * scale).ToArray())[86] - normal[86]) < 1e-12, "scale regression");
var result = block.Execute(x);
foreach (double gap in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var withGap = block.Execute([.. x.Take(73), gap, .. x]);
    Check(double.IsNaN(withGap[73]) && withGap.Skip(74).SequenceEqual(result), "restart");
}
var extreme = block.Execute(Enumerable.Range(0, 400).Select(i => i % 2 == 0 ? double.MaxValue : -double.MaxValue).ToArray());
Check(extreme.Skip(20).All(double.IsFinite), "opposite extremes");
var tail = block.Execute([..step, ..Enumerable.Repeat(1d, 75000)]);
Check(tail.Skip(20).All(double.IsFinite) && Math.Abs(tail.Last()) < 1e-12, "long flat tail");
block.Period = int.MaxValue;
Check(block.Execute(x).All(double.IsNaN), "short history");
Console.WriteLine($"Trendflex passed {checks} checks. Maximum absolute error {maxError:G8}.");
