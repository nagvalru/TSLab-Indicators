using System.Text.Json;
using TSLabIndicators;

var block = new WATrend();
int checks = 0, real = 0;
if (block.Set != 0) throw new Exception("Default Set must be 0");
void AssertNear(double x, double expected, string id, int i, double tol)
{
    if (!x.Equals(expected) &&
        (!double.IsFinite(x) || !double.IsFinite(expected) ||
         Math.Abs(x - expected) > tol * Math.Max(1, Math.Abs(expected))))
        throw new Exception($"{id} bar {i}: {x:R} vs {expected:R}");
    checks++;
}
// Independent formula: two price EMAs followed by a first difference.
// Work relative to the first price to keep the reference accurate on offsets.
double[] Reference(double[] prices, int set)
{
    int f = set == 0 ? 12 : 20, s = set == 0 ? 26 : 40;
    var output = new double[prices.Length];
    int start = 0;
    decimal fast = 0, slow = 0, previous = 0;
    for (int i = 0; i < prices.Length; i++)
    {
        if (!double.IsFinite(prices[i]))
        {
            start = i + 1;
            output[i] = double.NaN;
            previous = fast = slow = 0;
            continue;
        }
        decimal x = (decimal)prices[i] - (decimal)prices[start];
        fast = ((f - 1) * fast + 2 * x) / (f + 1);
        slow = ((s - 1) * slow + 2 * x) / (s + 1);
        decimal delta = (fast - slow) - previous;
        previous = fast - slow;
        if (i - start < 19)
        {
            output[i] = start > 0 ? double.NaN : 0;
            continue;
        }
        decimal sum = 0, squares = 0;
        for (int j = i - 19; j <= i; j++)
        {
            decimal a = (decimal)prices[j] - (decimal)prices[i];
            sum += a;
            squares += a * a;
        }
        double sigma = Math.Sqrt((double)((20 * squares - sum * sum) / 400));
        output[i] = 4 * sigma * (double)delta / 1000;
    }
    return output;
}
IList<double> Verify(string name, double[] x, int set, double tolerance = 2e-10)
{
    block.Set = set;
    var copy = x.ToArray();
    var y = block.Execute(x);
    if (y.Count != x.Length || !x.SequenceEqual(copy)) throw new Exception(name);
    var expected = Reference(x, set);
    for (int i = 0; i < y.Count; i++)
        AssertNear(y[i], expected[i], $"{name}/{set}", i, expected[i] == 0 ? 0 : tolerance);
    return y;
}
var rng = new Random(208);
var random = Enumerable.Range(0, 13000).Select(_ => rng.Next(-5000, 5000) / 8d).ToArray();
double[] step = Enumerable.Repeat(0.1, 60).Concat(Enumerable.Repeat(0.2, 68)).ToArray();
foreach (int set in new[] { 0, 1 })
{
    Verify("empty", [], set);
    var full = Verify("random", random, set);
    for (int n = 1; n <= 120; n++)
    {
        var prefix = Verify("prefix", random[..n], set);
        for (int i = 0; i < n; i++) AssertNear(prefix[i], full[i], "repaint", i, 0);
    }
    if (full[19] == 0) throw new Exception("First full window lost");
    Verify("flat", Enumerable.Repeat(.1, 300).ToArray(), set);
    var jumped = Verify("jump to flat", step, set);
    if (!(jumped[60] > 0) || jumped.Skip(79).Any(x => x != 0))
        throw new Exception("Flat range produced a signal");
    var ramp = Enumerable.Range(0, 250).Select(i => i + 10d).ToArray();
    Verify("ramp", ramp, set);
    var shifted = Verify("offset", random.Select(p => p + 1e11).ToArray(), set);
    var larger = Verify("scale", random.Select(p => 10 * p).ToArray(), set);
    var opposite = Verify("negative scale", random.Select(p => -p).ToArray(), set);
    for (int i = 0; i < full.Count; i++)
    {
        AssertNear(shifted[i], full[i], "offset", i, 0);
        AssertNear(larger[i], 100 * full[i], "scale", i, 2e-10);
        AssertNear(opposite[i], -full[i], "reverse", i, 0);
    }
    foreach (var missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var prices = random[..157];
        prices[0] = prices[17] = prices[54] = prices[55] = prices[^1] = missing;
        var y = Verify("gap", prices, set);
        if (!double.IsNaN(y[74]) || !double.IsFinite(y[75])) throw new Exception("restart");
        var tail = block.Execute(prices[56..]);
        for (int i = 75; i < prices.Length; i++)
            AssertNear(y[i], tail[i - 56], "restarted series", i, 0);
    }
    var tiny = block.Execute(step.Select(x => x * 1e-14).ToArray());
    if (!(tiny[60] > 0 && tiny[79] == 0)) throw new Exception("Small prices");
}
foreach (int set in new[] { -1, 2 })
{
    block.Set = set;
    try { block.Execute(random); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
foreach (var path in args)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(path));
    var prices = data.RootElement.GetProperty("Src").EnumerateArray()
        .Select(b => b.GetProperty("close").GetDouble()).ToArray();
    foreach (var set in new[] { 0, 1 }) Verify("market", prices, set);
    real += prices.Length;
}
Console.WriteLine($"WATrend passed {checks} values, real bars {real}.");
