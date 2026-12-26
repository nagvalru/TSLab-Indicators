using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0, matches = 0;
double maxError = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}
void Near(double value, double expected, string key, double tolerance = 1e-10)
    => Check(Math.Abs(value - expected) <= tolerance, $"{key}: {value:R} vs {expected:R}");
void Throws<T>(Action act) where T : Exception
{
    try { act(); throw new Exception(typeof(T).Name + " expected"); }
    catch (T) { checks++; }
}
var block = new TwoPeriodDEMA();
Check(block.Period == 7 && block.SmoothPeriod == 15, "defaults");
Check(block.GetType().GetProperties().Where(p => p.IsDefined(typeof(HandlerParameter), false))
    .Select(p => p.Name).Order().SequenceEqual(["Period", "SmoothPeriod"]), "two periods");
Throws<ArgumentOutOfRangeException>(() => block.Period = 0);
Throws<ArgumentOutOfRangeException>(() => block.SmoothPeriod = -1);
Throws<ArgumentNullException>(() => block.Execute(null!));
Throws<ArgumentOutOfRangeException>(() => block.Execute(1, -1));
Throws<InvalidOperationException>(() => block.Execute(1, 1));
Near(block.Execute(4, 0), 4, "first");
Near(block.Execute(8, 0), 8, "replace first");
Near(block.Execute(12, 1), 9.875, "default second");
Near(block.Execute(12, 1), 9.875, "replace second");
Throws<InvalidOperationException>(() => block.Execute(1, 3));
block.Period = 3;
Throws<InvalidOperationException>(() => block.Execute(1, 2));
block.Execute(1, 0);
block.SmoothPeriod = 5;
Throws<InvalidOperationException>(() => block.Execute(1, 1));
var known = block.Execute([10, 20, 40, 5]);
Near(known[1], 55.0 / 3, "second");
Near(known[2], 685.0 / 18, "third");
Near(known[3], 1705.0 / 108, "fourth");
Check(block.Execute([2, double.NaN, 5]).Skip(1).All(double.IsNaN), "gap");
block.Period = block.SmoothPeriod = 1;
Check(block.Execute([2, double.NaN, 5]).SequenceEqual([2, double.NaN, 5]), "unit periods");
block.Execute(10, 0);
block.Execute(20, 1);
block.Execute(30, 2);
Throws<InvalidOperationException>(() => block.Execute(20, 1));

void Test(int n, int m, double[] x, double[]? reference = null)
{
    block.Period = n;
    block.SmoothPeriod = m;
    var output = block.Execute(x);
    Check(output.Count == x.Length, "length");
    double first = 0, second = 0;
    for (int i = 0; i < x.Length; i++)
    {
        first = i == 0 ? x[i] : ((n - 1) * first + 2 * x[i]) / (n + 1);
        second = i == 0 ? x[i] : ((m - 1) * second + 2 * first) / (m + 1);
        Near(output[i], 2 * first - second, "weighted average", 1e-8);
        if (reference != null)
        {
            maxError = Math.Max(maxError, Math.Abs(output[i] - reference[i]));
            Near(output[i], reference[i], "original", 1e-9);
            matches++;
        }
        if (i % 5 == 0) block.Execute(x[i] + 30, i);
        Near(block.Execute(x[i], i), output[i], "bar", 0);
        if (i == x.Length / 2)
        {
            block.Execute([99, 123, 456]);
            Check(block.Execute(x[..(i + 1)]).SequenceEqual(output.Take(i + 1)), "prefix");
            Near(block.Execute(x[i], i), output[i], "independent runs", 0);
        }
    }
}
var random = new Random(49);
var noise = Enumerable.Range(0, 1000).Select(_ => random.NextDouble() * 200 - 100).ToArray();
foreach (var n in new[] { 1, 3, 7, 50, 100 })
    foreach (var m in new[] { 1, 5, 15, 50, 100 })
    {
        Test(n, m, []);
        Test(n, m, [12]);
        Test(n, m, noise);
        Test(n, m, Enumerable.Repeat(50.0, 102).ToArray());
        Test(n, m, Enumerable.Range(0, 110).Select(i => i < 50 ? 100.0 : 110).ToArray());
    }
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    foreach (var q in file.RootElement.EnumerateArray())
    {
        double[] Get(string name) => q.GetProperty(name).EnumerateArray().Select(e => e.GetDouble()).ToArray();
        Test(q.GetProperty("n").GetInt32(), q.GetProperty("m").GetInt32(), Get("x"), Get("r"));
    }
    Console.WriteLine($"Original: {matches} points, maximum error {maxError:R}.");
}
Console.WriteLine($"TwoPeriodDEMA: {checks} checks passed.");
