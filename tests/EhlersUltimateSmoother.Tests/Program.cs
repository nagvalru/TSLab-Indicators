using TSLabIndicators;

var block = new EhlersUltimateSmoother();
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

// Independent evaluation of the five-term formula on levels.
static double[] Expected(double[] x, int n)
{
    // Keep the coefficients in decimal too. Rounding them to 15 digits
    // before applying a long-period recurrence can distort its transient.
    decimal q = 4.4428829381583662470158809901m / n;
    decimal a = 1, cosine = 1, expTerm = 1, cosTerm = 1;
    for (int j = 1; j <= 48; j++)
    {
        expTerm *= -q / j;
        cosTerm *= -q * q / (2 * j * (2 * j - 1));
        a += expTerm;
        cosine += cosTerm;
    }
    decimal b = 2 * a * cosine;
    decimal c = -a * a;
    decimal k = (1 + b - c) / 4;
    var y = Array.ConvertAll(x, v => (decimal)v);
    for (int i = 2; i < y.Length; i++)
        y[i] = (1 - k) * (decimal)x[i] + (2 * k - b) * (decimal)x[i-1]
             - (k + c) * (decimal)x[i-2] + b * y[i-1] + c * y[i-2];
    return Array.ConvertAll(y, v => (double)v);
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
        if (i < 2) { Check(input[i] == y[i], "seed"); continue; }
        double error = Math.Abs(y[i] - expected[i]);
        maxError = Math.Max(maxError, error);
        Check(error < 1e-9, $"N={n} bar={i} error={error:G17}");
    }
    foreach (int length in new[] { 0, 1, 2, 3, 5, n, 2*n, 700 })
        Check(block.Execute(input.Take(length).ToArray()).SequenceEqual(y.Take(length)), "append");
}
var random = new Random(464);
var x = Enumerable.Range(0, 2600).Select(i => random.Next(-90000, 90000) / 128d).ToArray();
foreach (int n in new[] { 2, 3, 4, 5, 7, 9, 19, 20, 21, 33, 99, 199, 200, 201, 503 })
{
    Verify(x, n);
    foreach (double value in new[] { 0.0, 100, -1, .1, 1e14, double.MaxValue, double.MinValue, double.Epsilon })
        Check(block.Execute(Enumerable.Repeat(value, 550).ToArray()).All(v => v == value), "flat");
    foreach (double step in new[] { .125, -.125, 1, -3.25 })
    {
        var line = Enumerable.Range(0, 700).Select(i => 1e14 + step * i).ToArray();
        Check(block.Execute(line).SequenceEqual(line), "affine input");
    }
}
block.Period = 20;
Verify([0,0,1,1,1,1,1,1], 20);
var edge = block.Execute([0,0,1,1,1,1,1,1]);
Check(Math.Abs(edge[2] - .19911882129141215) < 1e-15, "first filtered bar");
Check(Math.Abs(edge[7] - 1.1760664976526178) < 1e-14, "step response");
var result = block.Execute(x);
foreach (double gap in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var withGap = block.Execute([.. x.Take(73), gap, .. x]);
    Check(double.IsNaN(withGap[73]) && withGap.Skip(74).SequenceEqual(result), "restart");
}
foreach (int shift in new[] { -950, -800, -401, 405, 800, 950 })
{
    var scaled = block.Execute(x.Select(v => Math.ScaleB(v, shift)).ToArray());
    Check(scaled.Select(v => Math.ScaleB(v, -shift)).SequenceEqual(result), "scale");
}
// With period 20 the third output exceeds the double range. The
// scaled state must still recover once the output is representable.
var extreme = block.Execute([double.MaxValue, -double.MaxValue, double.MaxValue, ..Enumerable.Repeat(0d, 200)]);
Check(double.IsNegativeInfinity(extreme[2]) && extreme.Skip(40).All(double.IsFinite), "recovery");
block.Period = 2;
var opposite = block.Execute([double.MaxValue, -double.MaxValue, double.MaxValue]);
Check(Math.Abs(opposite[2] / 2.1503564653654987e307 - 1) < 1e-13, "opposite extremes");
block.Period = 20;
var tail = block.Execute([0d, 0d, 1d, ..Enumerable.Repeat(1d, 75000)]);
Check(tail.All(double.IsFinite) && tail.Last() == 1d, "long flat tail");
block.Period = int.MaxValue;
Check(Math.Abs(block.Execute([0,0,1])[2] - Math.Sqrt(2) * Math.PI / int.MaxValue) < 1e-17, "long period");
Console.WriteLine($"Ultimate Smoother passed {checks} checks. Maximum absolute error {maxError:G8}.");
