using TSLabIndicators;

var block = new EhlersInverseFisherTransform();
int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
Check(block.Period == 9 && block.Scale == .1, "Defaults");
foreach (var (n, k) in new[] { (0, 1d), (-1, 0), (1, double.NaN), (5, double.NegativeInfinity), (2, double.PositiveInfinity) })
{
    try { new EhlersInverseFisherTransform { Period = n, Scale = k }.Execute([]); throw new Exception("Invalid parameter"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { block.Execute(null!); throw new Exception("Null"); }
catch (ArgumentNullException) { checks++; }
Check(block.Execute([]).Count == 0, "Empty");

// Independent weighted average in decimal and a bounded exponential form.
static double Reference(double[] prices, int i, int n, double k)
{
    decimal sum = 0, weights = 0;
    for (int j = Math.Max(0, i - n + 1); j <= i; j++)
    {
        if (!double.IsFinite(prices[j])) continue;
        long weight = n - (i - j);
        sum += weight * (decimal)prices[j];
        weights += weight;
    }
    if (weights == 0) return 0;
    double x = (double)(sum / weights) * k;
    double e = Math.Exp(-2 * Math.Abs(x));
    return Math.CopySign((1 - e) / (1 + e), x);
}
void Compare(double[] input, int n, double k)
{
    var y = new EhlersInverseFisherTransform { Period = n, Scale = k }.Execute(input);
    Check(y.Count == input.Length, "Length");
    for (int i = 0; i < y.Count; i++)
    {
        double expected = Reference(input, i, n, k);
        double err = Math.Abs(y[i] - expected);
        Check(err < 1e-12 && Math.Abs(y[i]) <= 1, $"Bar {i}, {n}/{k}: {y[i]:R} vs {expected:R}");
        maxError = Math.Max(maxError, err);
    }
}
double nan = double.NaN;
var random = new Random(454);
double[] prices = Enumerable.Range(0, 512).Select(i => i % 23 < 3 ? nan : random.Next(-150, 151) * 0.125).ToArray();
foreach (int n in new[] { 1, 2, 3, 5, 8, 9, 10, 25, 99, 199, 200, 201, 309, int.MaxValue })
    foreach (double k in new[] { -1d, -.2, -.1, -.015, 0, .01, .1, .125, .2, 1, 2, 1e5 })
        Compare(prices, n, k);
Compare([nan, nan, 3, 6, nan, 9, nan, nan, nan], 3, .1);
Compare([10, 20, 30, nan, 0], 9, .1);
Compare([1, 2, nan, double.PositiveInfinity, 4, double.NegativeInfinity], 2, -1);
Check(block.Execute([81910, 81900, 81940]).All(v => v == 1), "Large positive values");
Check(block.Execute([-81910, -81900, -81940]).All(v => v == -1), "Large negative values");
double large = double.MaxValue;
Check(block.Execute([large, large]).All(v => v == 1), "Weighted overflow");
var direct = new EhlersInverseFisherTransform { Period = 1, Scale = 1 };
Check(direct.Execute([1e-20, -1e-20, 0]).SequenceEqual(new[] { 1e-20, -1e-20, 0 }), "Near zero");
Check(direct.Execute([1e260, double.Epsilon, nan, -1e-20]).SequenceEqual(new[] { 1d, double.Epsilon, 0, -1e-20 }), "Wide switch");
Check(new EhlersInverseFisherTransform { Scale = 0 }.Execute([large, large, nan]).All(v => v == 0), "Scale zero");
var reciprocal = new EhlersInverseFisherTransform { Scale = 1e-308 };
Check(reciprocal.Execute([large, large]).All(v => Math.Abs(v - Math.Tanh(large * 1e-308)) < 1e-15), "Small factor");
var reverse = new EhlersInverseFisherTransform { Scale = large };
Check(Math.Abs(reverse.Execute([double.Epsilon])[0] - double.Epsilon * large) < 1e-29, "Tiny price");
// The two very large terms cancel exactly. The middle term must survive.
var edge = new EhlersInverseFisherTransform { Scale = 1, Period = 4 };
var output = edge.Execute([large, 2, -large/2]);
Check(Math.Abs(output[2] - Math.Tanh(6.0 / 9)) < 1e-15, "Cancellation");
double[] extremes = [large, -large, nan, 0, 1e-200, 3, 2, 1, -8, 4, 9, 15, 20, 1];
Check(edge.Execute(extremes).Skip(8).SequenceEqual(edge.Execute(extremes[5..]).Skip(3)), "Extreme leaves window");
var all = block.Execute(prices);
for (int i = 1; i < 180; ++i)
    Check(block.Execute(prices[..i]).SequenceEqual(all.Take(i)), "Future data");
Console.WriteLine($"Inverse Fisher passed {checks} checks. Maximum absolute error {maxError:G6}.");
