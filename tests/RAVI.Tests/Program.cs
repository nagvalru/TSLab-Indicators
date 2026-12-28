using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected, string label, double tolerance = 3e-12)
{
    if (!double.IsFinite(expected) ? !expected.Equals(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"{label} expected {expected:R}, got {value:R}");
    checks++;
}

var block = new RAVI();
if (block.Period1 != 7 || block.Period2 != 65 || block.Execute([]).Count != 0)
    throw new Exception("defaults or empty input");
try { block.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
Check(block.Execute([5])[0], 0, "single");
Check(block.Execute([0])[0], double.NaN, "single zero");
var edge = new RAVI { Period1 = 3, Period2 = 20 };
Check(edge.Execute([1, 2, 3, 4])[3], 20, "partial second");
Check(edge.Execute([4, 3, 2, 1])[3], -20, "signed");
Check(edge.Execute([-4, -3, -2, -1])[3], -20, "negative base");
Check(edge.Execute([1, 2, 3, -6])[3], double.NaN, "zero partial");
Check(edge.Execute([1, 2, 3, -6, 1])[4], 100 * (-2d / 3 - 0.2) / 0.2, "resume");
var tiny = double.Epsilon;
Check(edge.Execute([tiny, 2*tiny, 3*tiny, 4*tiny])[3], 20, "subnormal");
Check(edge.Execute([1e307, 2e307, 3e307, 4e307])[3], 20, "large");
Check(edge.Execute([double.MaxValue, -double.MaxValue, tiny, 0])[3],
      double.NegativeInfinity, "wide ratio");
Check(edge.Execute([tiny, double.MaxValue, -double.MaxValue, 0])[3], -100, "wide nonzero base");
Check(edge.Execute([double.MaxValue, -double.MaxValue, tiny, -tiny])[3], double.NaN, "wide zero");
foreach (double price in new[] { 0.1, 0.0, -0.5, 1e-305, 1e300, double.MaxValue })
    foreach (var x in block.Execute(Enumerable.Repeat(price, 1024).ToArray()))
        Check(x, price == 0 ? double.NaN : 0, "flat", 0);

var balance = Enumerable.Range(0, 160).Select(i => i is >= 100 and < 110 ? -1d : 1d).ToArray();
var line = edge.Execute(balance);
for (int i = 109; i < 120; i++) Check(line[i], double.NaN, "exact zero denominator");
Check(line[120], 900, "first nonzero");
var step = Enumerable.Range(0, 300).Select(i => i < 100 ? 100.1 + i * .2 : 99.1).ToArray();
Check(block.Execute(step)[164], 0, "last old close rolls out", 0);
foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] data = [1, 7, 5, 21, missing, 4, 3, 2, 1];
    var series = edge.Execute(data);
    Check(series[4], double.NaN, "gap");
    for (int j = 0; j < 4; j++) Check(series[j + 5], edge.Execute(data[5..])[j], "restart", 0);
}
var varied = Enumerable.Range(0, 420).Select(i => (double)(i % 41 + 1)).ToArray();
var mixed = varied.Select((v, i) => Math.ScaleB(v, i < 120 ? 700 : i < 180 ? -400 : 12)).ToArray();
var mixedResult = block.Execute(mixed);
for (int j = 0; j < mixed.Length; j++)
{
    double avg(int p) => mixed.Take(j + 1).TakeLast(p).Average();
    Check(mixedResult[j], 100 * (avg(7) - avg(65)) / avg(65), "scale transition");
}
foreach (var sample in new[] { step, mixed, balance })
{
    var all = block.Execute(sample);
    for (int k = 1; k <= sample.Length; k++)
    {
        var prefix = block.Execute(sample[..k]);
        for (int i = 0; i < k; i++) Check(prefix[i], all[i], "prefix", 0);
    }
}
foreach (var pair in new[] { (0, -1, 3, 20), (61, 121, 60, 120) })
{
    var clamped = new RAVI { Period1 = pair.Item1, Period2 = pair.Item2 }.Execute(varied);
    var expected = new RAVI { Period1 = pair.Item3, Period2 = pair.Item4 }.Execute(varied);
    for (int i = 0; i < varied.Length; i++) Check(clamped[i], expected[i], "bounds", 0);
}

// Recompute each simple mean independently from the original observations.
void Verify(double[] prices)
{
    var means = new decimal[121][];
    for (int n = 3; n <= 120; ++n)
    {
        means[n] = new decimal[prices.Length];
        for (int i = 0; i < prices.Length; i++)
        {
            decimal sum = 0;
            for (int j = Math.Max(0, i - n + 1); j <= i; j++) sum += (decimal)prices[j];
            means[n][i] = sum / Math.Min(i + 1, n);
        }
    }
    for (int n = 3; n <= 60; ++n)
    for (int m = 20; m <= 120; ++m)
    {
        block.Period1 = n;
        block.Period2 = m;
        var values = block.Execute(prices);
        if (values.Count != prices.Length) throw new Exception("length");
        for (int i = 0; i < prices.Length; ++i)
        {
            decimal basis = means[m][i];
            Check(values[i], basis == 0 ? double.NaN : (double)(100m * (means[n][i] - basis) / basis), "reference");
        }
    }
}

Verify(balance);
Verify(step);
Verify(varied);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray());
}
Console.WriteLine($"RAVI: {checks} checks passed.");
