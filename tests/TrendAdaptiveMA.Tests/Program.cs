using System.Diagnostics;
using System.Globalization;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checkedValues = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checkedValues;
}

void Equal(double actual, double expected, string message) =>
    Check(Math.Abs(actual - expected) < 1e-8, $"{message}: {actual:R} != {expected:R}");

// Independent check for a simple average: select the length before each output.
// The price pair that affected it ends two bars before that output.
static double[] Simple(double[] input, int initial)
{
    var output = input.ToArray();
    int length = initial;
    for (int i = initial; i < input.Length; ++i)
    {
        if (i > initial && initial > 2)
        {
            double Gap(int bar) => input[bar] - input[Math.Max(1, bar - length + 1)..(bar + 1)].Average();
            double a = Gap(i - 3);
            double b = Gap(i - 2);
            if (a * b < 0) length = initial;
            else if ((input[i - 2] - input[i - 3]) * (b - a) > 0) length = Math.Max(2, length - 1);
        }
        output[i] = input[(i - length + 1)..(i + 1)].Average();
    }
    return output;
}

var block = new TrendAdaptiveMA();
Check(block.Period == 20 && block.Method == 0, "defaults");
try { block.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
double[] turn = [10,11,12,16,17,19,21,20,18,22,24,26,28,30,34,32,31,35,31,30,34,32,35,40];
int[] points = [5,7,9,10,12,16,20,23];
double[][] expected =
[
    [15,19.25,20,23,25,31.5,32.2,34.2],
    [17.6666666667,19.2666666667,20.8777777778,21.9185185185,24.8526748971,31.1617558299,32.583877119,35.4890338984],
    [15,19.8333333333,20.3055555556,21.8472222222,24.0423611111,32.0011766975,32.3233372557,33.8167666274],
    [16.4,19.8,20.3333333333,23.3333333333,26,31.8333333333,32.2666666667,35.6],
    [19.2,20.9,20.4,23.4,28.4,30.8333333333,32.4,38.4],
    [17.8333333333,19.4537037037,20.1493055556,21.1152777778,24.1784606481,33.2983313641,32.7148910879,34.1329988662]
];
var rng = new Random(57);
var walk = Enumerable.Range(0, 340).Select(i => (double)rng.Next(-250, 300)).ToArray();
double[][] cases = [
    [], [3], [4,5], [1,2,4,0], turn, walk,
    Enumerable.Range(1, 150).Select(i => (double)i).ToArray(),
    Enumerable.Range(0, 120).Select(i => i == 61 ? -300d : 10).ToArray(),
    Enumerable.Range(0, 100).Select(i => i < 50 ? 50d : 200d).ToArray(),
    Enumerable.Repeat(50d, 120).ToArray()
];
for (int method = 0; method <= 5; method++)
{
    var h = new TrendAdaptiveMA { Method = method, Period = 5 };
    var y = h.Execute(turn);
    for (int i = 0; i < points.Length; i++)
        Equal(y[points[i]], expected[method][i], $"reference {method} {i}");
    foreach (int n in new[] { 1, 2, 3, 5, 20, 50 })
    {
        h.Period = n;
        foreach (var x in cases)
        {
            var before = x.ToArray();
            var actual = h.Execute(x);
            Check(actual.Count == x.Length && before.SequenceEqual(x), "input");
            Check(actual.All(double.IsFinite), "unexpected gap");
            Check(actual.Take(Math.Max(2,n)).SequenceEqual(x.Take(Math.Max(2,n))), "initial prices");
            if (n == 1)
                Check(new TrendAdaptiveMA { Period = 2, Method = method }.Execute(x).SequenceEqual(actual), "period one");
            if (method == 0)
                Check(actual.SequenceEqual(Simple(x, Math.Max(2,n))), "independent SMA");
            if (x == cases[^1])
                foreach (double value in actual) Equal(value, 50, "constant");
            for (int k = 0; k < x.Length; k += 3)
                Check(h.Execute(x[..k]).SequenceEqual(actual.Take(k)), $"prefix {method} {n} {k}");
        }
        foreach (var missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            var split = h.Execute([.. walk, missing, .. walk]);
            Check(double.IsNaN(split[walk.Length]), "missing");
            Check(split.Take(walk.Length).SequenceEqual(split.Skip(walk.Length + 1)), "restart");
        }
    }
}
var ramp = block.Execute(cases[6]);
Equal(ramp[19], 20, "last copied point");
Equal(ramp[20], 11.5, "first average");
Equal(ramp[21], 13, "first shortened window");
var changed = new TrendAdaptiveMA { Period = 5 }.Execute(turn);
Equal(changed[10], 23, "length two");
Equal(changed[11], 22, "reset overrides shortening");
Check(block.Execute(walk).SequenceEqual(new TrendAdaptiveMA { Method = 9 }.Execute(walk)), "method fallback");
Console.WriteLine($"TrendAdaptiveMA OK, {checkedValues} checks");
var input = Enumerable.Range(0, 100000).Select(i => walk[i % walk.Length]).ToArray();
for (int i = 0; i < 10; ++i) block.Execute(input);
var sw = Stopwatch.StartNew();
long allocation = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 20; ++i) GC.KeepAlive(block.Execute(input));
long bytes = GC.GetAllocatedBytesForCurrentThread() - allocation;
Console.WriteLine($"100000 bars {sw.Elapsed.TotalMilliseconds / 20:F3} ms, {bytes / 20} bytes");
