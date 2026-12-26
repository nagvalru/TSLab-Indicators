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
var block = new TwoFactorLinearRegression();
Check(block.Depth == 50 && block.GetType().GetProperties().Single(
    p => p.IsDefined(typeof(HandlerParameter), false)).Name == "Depth", "Depth");
Throws<ArgumentOutOfRangeException>(() => block.Depth = 2);
Throws<ArgumentException>(() => block.Execute([], [1], [1]));
Throws<ArgumentException>(() => block.Execute([1], [1], []));
Throws<ArgumentNullException>(() => block.Execute([1], [2], null!));
Throws<ArgumentOutOfRangeException>(() => block.Execute(1, 2, 3, -1));
Throws<InvalidOperationException>(() => block.Execute(1, 2, 3, 5));
block.Depth = 3;
double[] u = [1, 0, 1, 2, 4], v = [0, 1, 1, -1, 3], z = [9999, 2, -3, -1, 7];
var exact = block.Execute(u, v, z);
Check(exact.Take(3).All(t => t == 0), "warmup");
Near(exact[3], 7, "first");
Near(exact[4], -1, "next");
for (int i = 0; i <= 3; i++) Near(block.Execute(u[i], v[i], z[i], i), exact[i], "bar");
Near(block.Execute(0, 1, z[3], 3), -3, "replace open bar");
Near(block.Execute(2, -1, z[3], 3), 7, "restore");
Throws<InvalidOperationException>(() => block.Execute(0, 1, 0, 2));
block.Depth = 4;
Throws<InvalidOperationException>(() => block.Execute(0, 1, 0, 4));
Check(block.Execute(1, 2, 3, 0) == 0, "restart");
block.Depth = int.MaxValue;
Check(block.Execute([1], [1], [1])[0] == 0 && block.Execute(2, 1, 7, 0) == 0, "short");
block.Depth = 3;
var gap = block.Execute([1, 0, 1, 2, 0, 1, 1], [0, 1, 1, -1, 1, 0, 1], [0, double.NaN, -3, -1, 7, -3, 2]);
Check(double.IsNaN(gap[3]) && double.IsFinite(gap[4]), "target gap");
var noChange = block.Execute(u, v, [double.NaN, 2, -3, -1, -6]);
Near(noChange[3], 7, "future and unused target");
Check(noChange[4] != exact[4], "current target");
Near(block.Execute([1, 2, 3, 2], [2, 4, 6, 0], [1, 5, 10, 15])[3], 5, "rank break");
Near(block.Execute([0, 0, 0, 1], [0, 0, 0, 1], [1, 5, 10, 15])[3], 0, "zero features");
Near(block.Execute([1e150, 0, 1e150, 2e150], [0, 1e-150, 1e-150, -1e-150], z[..4])[3], 7, "scale");

void Test(string key, int n, double[] x, double[] y, double[] target, double[]? reference = null)
{
    block.Depth = n;
    var result = block.Execute(x, y, target);
    var reverse = block.Execute(y, x, target);
    Check(result.Count == x.Length, key + " length");
    for (int i = 0; i < result.Count; i++)
    {
        double f = block.Execute(x[i], y[i], target[i], i);
        Check(result[i] == f && double.IsFinite(f), key + " stream vs bar " + i);
        Near(reverse[i], f, key + " swap", 2e-7);
        if (reference != null)
        {
            Near(f, reference[i], key + " original " + i, 2e-7);
            maxError = Math.Max(maxError, Math.Abs(f - reference[i]));
            matches++;
        }
        if (i < n) Check(f == 0, "zero");
        if (key == "known" && i >= n) Near(f, 2 * x[i] - 3 * y[i], "known");
    }
    foreach (var m in new[] { 0, 1, n, n + 1, n + 2, x.Length / 2, x.Length - 1 })
        if (m >= 0 && m < x.Length)
            Check(block.Execute(x[..m], y[..m], target[..m]).SequenceEqual(result.Take(m)), key + " prefix");
}

var random = new Random(48);
double[] Series(Func<int, double> f) => Enumerable.Range(0, 500).Select(f).ToArray();
double[] x1 = Series(i => random.NextDouble() * 4 - 2);
double[] x2 = Series(i => random.NextDouble() * 5 + 2);
double[] t = Series(i => i == 0 ? 8888 : 2 * x1[i - 1] - 3 * x2[i - 1]);
foreach (int n in new[] { 3, 4, 7, 15, 16, 17, 50, 100, 200, 500 })
{
    Test("known", n, x1, x2, t);
    Test("constant", n, Series(i => 8), Series(i => 2), Series(i => 5), Series(i => i < n ? 0 : 5));
}
matches = 0;
maxError = 0;
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    foreach (var q in file.RootElement.EnumerateArray())
    {
        double[] Get(string name) => q.GetProperty(name).EnumerateArray().Select(e => e.GetDouble()).ToArray();
        Test(q.GetProperty("key").GetString()!, q.GetProperty("depth").GetInt32(), Get("x"), Get("y"), Get("z"), Get("r"));
    }
    Console.WriteLine($"Original: {matches} points, maximum error {maxError:R}.");
}
Console.WriteLine($"TwoFactorLinearRegression: {checks} checks passed.");
