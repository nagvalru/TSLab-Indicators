using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
    checks++;
}

IList<double> Run(double[] input, int period = 8) =>
    new FisherCyberCycle { Period = period }.Execute(input);

// Literal smoother and a direct search of every window, independent of
// the simplified price differences and circular queues in the handler.
double[] Reference(double[] source, int period)
{
    var smooth = new double[source.Length];
    var cycle = new double[source.Length];
    var level = new double[source.Length];
    var result = new double[source.Length];
    Array.Fill(result, double.NaN);
    int first = 0;
    for (int i = 0; i < source.Length; i++)
    {
        if (!double.IsFinite(source[i])) { first = i + 1; continue; }
        int k = i - first;
        if (k < 2) continue;
        if (k >= 3)
            smooth[i] = (source[i] + 2 * source[i - 1] + 2 * source[i - 2] + source[i - 3]) / 6;
        cycle[i] = k < 6
            ? (source[i] - 2 * source[i - 1] + source[i - 2]) / 4
            : Math.Pow(.965, 2) * (smooth[i] - 2 * smooth[i - 1] + smooth[i - 2])
              + 1.86 * cycle[i - 1] - .8649 * cycle[i - 2];
        if (k < period + 1) continue;
        double min = cycle[i], max = min;
        for (int j = i - period + 1; j < i; ++j)
        {
            min = Math.Min(min, cycle[j]);
            max = Math.Max(max, cycle[j]);
        }
        level[i] = min == max ? .5 : (cycle[i] - min) / (max - min);
        if (k < period + 4) continue;
        double x = 1.98 * (.4 * level[i] + .3 * level[i - 1] + .2 * level[i - 2] + .1 * level[i - 3] - .5);
        result[i] = .5 * Math.Log((1 + x) / (1 - x));
    }
    return result;
}

void Matrix(double[] data)
{
    var copy = data.ToArray();
    foreach (int n in Enumerable.Range(4,47).Concat(new[] { 51, 100, 200, 256, 257, 400, 680, 681 }))
    {
        var actual = Run(data, n);
        var expected = Reference(data, n);
        Check(actual.Count == data.Length, "length");
        int valid = 0;
        for (int i = 0; i < data.Length; ++i)
        {
            valid = double.IsFinite(data[i]) ? valid + 1 : 0;
            if (valid < n + 5)
                Check(double.IsNaN(actual[i]), "warm-up");
            else
            {
                if (Math.Abs(actual[i] - expected[i]) > 1e-8)
                    throw new Exception($"bar={i}, period={n}, actual={actual[i]:R}, expected={expected[i]:R}");
                Check(double.IsFinite(expected[i]) && Math.Abs(actual[i]) <= Math.Atanh(.99), "range");
            }
        }
        Check(data.SequenceEqual(copy), "input changed");
    }
}
Check(new FisherCyberCycle().Period == 8, "default");
foreach (int n in new[] { int.MinValue, 0, 1, 2, 3 })
{
    try { Run([], n); throw new Exception("accepted invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { new FisherCyberCycle().Execute(null!); throw new Exception("missing source"); }
catch (ArgumentNullException) { checks++; }
Check(Run([1, 2], int.MaxValue).All(double.IsNaN), "oversize");
for (int len = 0; len < 25; ++len) Matrix(new double[len]);
var rng = new Random(73);
var quotes = Enumerable.Range(0, 900).Select(i => rng.Next(-120, 300) / 8d).ToArray();
Matrix(quotes);
var data = quotes.ToArray();
data[0] = double.NaN;
data[210] = double.PositiveInfinity;
data[211] = double.NegativeInfinity;
data[670] = double.NaN;
Matrix(data);
Check(Run(data).Skip(671).SequenceEqual(Run(data[671..])), "reset");
var baseline = Run(quotes);
for (int j = 0; j <= quotes.Length; j += 3)
    Check(baseline.Take(j).SequenceEqual(Run(quotes[..j])), "prefix");
Check(baseline.SequenceEqual(Run(quotes.Select(v => 4 * v + 100000).ToArray())), "level and scale");
var reversed = Run(quotes.Select(v => -v).ToArray());
for (int i = 12; i < quotes.Length; ++i)
    Check(Math.Abs(reversed[i] + baseline[i]) < 1e-12, "sign");
foreach (double p in new[] { 0, 100d, -.3, double.MaxValue })
    Check(Run(Enumerable.Repeat(p, 1000).ToArray()).Skip(12).All(v => v == 0), "flat input");
Check(Run(Enumerable.Range(0, 1000).Select(i => i * .25).ToArray()).Skip(12).All(v => v == 0), "linear input");
var impulse = new double[960];
impulse[100] = 100;
Matrix(impulse);
Matrix(Enumerable.Range(0, 900).Select(i => (double)(i / 9 % 6)).ToArray());
Check(Run(Enumerable.Range(0, 500).Select(i => i % 3 == 0 ? double.MaxValue : double.MinValue).ToArray())
    .Skip(12).All(double.IsFinite), "finite range");
if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    foreach (string key in new[] { "Mid", "Closing" })
    {
        var bars = doc.RootElement.GetProperty(key).EnumerateArray().Select(v => v.GetDouble()).ToArray();
        Matrix(bars);
        var shifted = Run(bars.Select(v => v + 100000).ToArray());
        var line = Run(bars);
        for (int i = 12; i < bars.Length; ++i) Check(Math.Abs(line[i] - shifted[i]) < 1e-8, "translation");
        Console.WriteLine($"{key}: {bars.Length} bars, 55 periods.");
    }
}
Console.WriteLine($"Fisher Cyber Cycle passed {checks} checks.");
