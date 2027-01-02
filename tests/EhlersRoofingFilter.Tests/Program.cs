using TSLabIndicators;

var block = new EhlersRoofingFilter();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(block.HPPeriod == 48 && block.SSPeriod == 10, "Defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }
foreach (int n in new[] { -1, 0, 1 })
foreach (bool first in new[] { false, true })
{
    block.HPPeriod = first ? n : 48;
    block.SSPeriod = first ? 10 : n;
    try { block.Execute([]); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException e) { Check(e.ParamName == (first ? "HPPeriod" : "SSPeriod"), "parameter"); }
}

static decimal[] Reference(double[] source, int h, int s)
{
    // Direct recurrences with decimal accumulators, independent of the factored states.
    var x = Array.ConvertAll(source, v => double.IsNaN(v) ? 0m : (decimal)v);
    double angle = .707 * 2 * Math.PI / h;
    decimal alpha = (decimal)((Math.Cos(angle) + Math.Sin(angle) - 1) / Math.Cos(angle));
    decimal b = 1 - alpha;
    decimal k = (1 - alpha / 2) * (1 - alpha / 2);
    double q = Math.Sqrt(2) * Math.PI / s;
    decimal c = (decimal)(2 * Math.Exp(-q) * Math.Cos(q));
    decimal d = (decimal)Math.Exp(-2 * q);
    var u = new decimal[x.Length];
    var y = new decimal[x.Length];
    for (int i = 2; i < x.Length; ++i)
    {
        u[i] = k * (x[i] - 2 * x[i-1] + x[i-2]) + 2 * b * u[i-1] - b * b * u[i-2];
        y[i] = (1 - c + d) * (u[i] + u[i-1]) / 2 + c * y[i-1] - d * y[i-2];
    }
    return y;
}
void Verify(double[] x, int h = 48, int s = 10)
{
    block.HPPeriod = h;
    block.SSPeriod = s;
    var copy = x.ToArray();
    var values = block.Execute(x);
    Check(x.SequenceEqual(copy) && values.Count == x.Length, "input or length");
    var expected = Reference(x, h, s);
    for (int i = 0; i < x.Length; ++i)
    {
        double err = Math.Abs(values[i] - (double)expected[i]);
        maxError = Math.Max(maxError, err);
        Check(err <= 1e-8 * Math.Max(1, Math.Abs((double)expected[i])), $"{h}/{s}, bar {i}: {err:G17}");
    }
    Check(values.SequenceEqual(block.Execute(x)), "repeat");
    foreach (int n in new[] { 0, 1, 2, 3, 10, 48, 96, 191 })
        Check(values.Take(n).SequenceEqual(block.Execute(x.Take(n).ToArray())), "prefix");
}
var x = Enumerable.Range(0, 402).Select(i => 110 + i / 32.0 + ((17 * i) % 37) / 8.0).ToArray();
foreach (int hp in new[] { 2, 3, 4, 10, 47, 48, 49, 199, 200, 201 })
foreach (int ss in new[] { 2, 3, 9, 10, 11, 48, 199, 200, 201 })
    Verify(x, hp, ss);
Verify([]);
Verify([10]);
Verify([5, 6, 7, 9], 2, 2);
Verify([10, 11, 14, 13, 12, double.NaN, 10, 9, 13, 14]);
Verify([double.NaN, double.NaN, 1, double.NaN, 1]);
var step = Enumerable.Range(0, 192).Select(i => i < 80 ? 0d : 1d).ToArray();
Verify(step);
var normal = block.Execute(step);
Check(Math.Abs(normal[80] - 0.115639785502) < 1e-12, "first step response");
foreach (int p in new[] { -800, -400, 400, 800, 1023 })
    Check(normal.SequenceEqual(block.Execute(step.Select(v => Math.ScaleB(v, p)).ToArray())
        .Select(v => Math.ScaleB(v, -p))), "scale");
foreach (double v in new[] { 0d, 100d, double.MaxValue, -double.MaxValue })
    Check(block.Execute(Enumerable.Repeat(v, 300).ToArray()).All(y => y == 0), "constant");
Check(block.Execute(Enumerable.Range(0, 300).Select(i => (double)i).ToArray()).All(y => y == 0), "linear");
Check(block.Execute([1, 2, double.NaN, 5]).SequenceEqual(block.Execute([1, 2, 0, 5])), "NaN");
var tail = block.Execute([..step, ..Enumerable.Repeat(1d, 75000)]);
Check(tail.All(double.IsFinite) && Math.Abs(tail.Last()) < 1e-12, "long flat tail");
block.HPPeriod = block.SSPeriod = int.MaxValue;
var slow = block.Execute(step);
Check(slow[80] > 4e-18 && slow[80] < 4.5e-18, "long periods");
Console.WriteLine($"Roofing Filter passed {checks} checks. Maximum absolute error {maxError:G8}.");
