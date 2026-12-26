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
var block = new ADXVMA();
Check(block.AdxVmaPeriod == 10, "default period");
Check(block.GetType().GetProperties().Single(p => p.IsDefined(typeof(HandlerParameter), false))
    .Name == "AdxVmaPeriod", "one parameter");
Throws<ArgumentNullException>(() => block.Execute(null!));
Check(block.Execute([]).Count == 0, "empty");
Check(block.Execute([5, 6, 9]).All(x => x == 0), "insufficient history");
var constant = block.Execute(Enumerable.Repeat(100.0, 100).ToArray());
Check(constant.Take(10).All(x => x == 0), "initial zeros");
Near(constant[10], 10, "first");
Near(constant[11], 19, "second");
Near(constant[12], 27.1, "third");
block.AdxVmaPeriod = -1;
Check(block.AdxVmaPeriod == 1, "clamp");
Check(block.Execute([90, 8, 7, 9]).SequenceEqual([0.0, 8, 8, 8]), "two strength values for a period of one");

// Independent check with full histories and explicit minimum and maximum.
static double[] Reference(double[] source, int period)
{
    var y = new double[source.Length];
    var strength = new double[source.Length];
    double up = 0, down = 0, a = 0, b = 0;
    for (int i = period; i < source.Length; i++)
    {
        double d = source[i] - (i == period ? 0 : source[i - 1]);
        up = ((period - 1) * up + Math.Max(0, d)) / period;
        down = ((period - 1) * down + Math.Max(0, -d)) / period;
        double move = up + down;
        a = ((period - 1) * a + (move == 0 ? 0 : up / move)) / period;
        b = ((period - 1) * b + (move == 0 ? 0 : down / move)) / period;
        double ratio = a + b == 0 ? 0 : Math.Abs(a - b) / (a + b);
        strength[i] = ((period - 1) * strength[i - 1] + ratio) / period;
        var window = strength[(i + 1 - Math.Max(2, period))..(i + 1)];
        double low = window.Min(), range = window.Max() - low;
        double weight = range == 0 ? 0 : (strength[i] - low) / range / period;
        y[i] = y[i - 1] + weight * (source[i] - y[i - 1]);
    }
    return y;
}

void Test(int n, double[] x, double[]? reference = null)
{
    block.AdxVmaPeriod = n;
    double[] input = x.ToArray();
    var y = block.Execute(x);
    Check(y.Count == x.Length && input.SequenceEqual(x), "length or input");
    double[] expected = Reference(x, n);
    for (int i = 0; i < x.Length; i++)
    {
        Near(y[i], expected[i], "reference", 1e-8);
        if (reference != null)
        {
            maxError = Math.Max(maxError, Math.Abs(y[i] - reference[i]));
            Near(y[i], reference[i], "original", 0);
            matches++;
        }
    }
    foreach (var k in new[] { 1, n, n + 1, n * 2, x.Length / 2, x.Length - 1 })
        if (k >= 0 && k <= x.Length)
            Check(block.Execute(x[..k]).SequenceEqual(y.Take(k)), "prefix");
    for (int i = 0; i < Math.Min(n, input.Length); i++) input[i] = double.NaN;
    Check(block.Execute(input).SequenceEqual(y), "ignored prefix");
    if (input.Length > n)
    {
        input[n] = double.NaN;
        Check(block.Execute(input).Skip(n).All(double.IsNaN), "missing input");
    }
    Check(block.Execute(x).SequenceEqual(y), "independent runs");
}

var random = new Random(50);
foreach (var n in new[] { 1, 2, 5, 7, 10, 15, 20, 30, 50, 100 })
{
    Test(n, new double[200]);
    Test(n, Enumerable.Range(0, 2500).Select(i => random.NextDouble() * 4 - 2).ToArray());
    Test(n, Enumerable.Range(0, 600).Select(i => i < 250 ? 100.0 : 90).ToArray());
    Test(n, Enumerable.Range(0, 750).Select(i => Math.Sin(i * 0.1) * 100).ToArray());
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    foreach (var q in file.RootElement.EnumerateArray())
    {
        double[] Get(string name) => q.GetProperty(name).EnumerateArray().Select(e => e.GetDouble()).ToArray();
        Test(q.GetProperty("n").GetInt32(), Get("x"), Get("r"));
    }
    Console.WriteLine($"Original: {matches} points, maximum error {maxError:R}.");
}
Console.WriteLine($"ADXVMA: {checks} checks passed.");
