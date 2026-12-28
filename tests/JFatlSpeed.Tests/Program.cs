using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
void Compare(IList<double> got, IList<double> expected, string label)
{
    Check(got.Count == expected.Count, label);
    for (int i = 0; i < got.Count; ++i)
    {
        double a = got[i], b = expected[i];
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-10))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

IList<double> Run(double[] data, int length = 8, int period = 1, int smooth = 2)
    => new JFatlSpeed { Length = length, MOMPeriod = period, Smooth = smooth }.Execute(data);

// Compare against three separate blocks, with an explicit lag on each finite run.
void Matrix(double[] data)
{
    var original = data.ToArray();
    foreach (var (n, p, q) in Enumerable.Range(1, 50).Select(x => (1 + x % 20, x, 20 - x % 20))
        .Concat([(8, 1, 2), (1, 1, 1), (20, 50, 20), (5, 10, 3)]))
    {
        var line = new JFatl { Length = n, Phase = 100 }.Execute(data);
        var changes = new double[data.Length];
        var previous = new Queue<double>();
        int start = 0;
        for (int i = 0; i < changes.Length; ++i)
        {
            if (!double.IsFinite(data[i]))
            {
                changes[i] = double.NaN;
                start = i + 1;
                previous.Clear();
                continue;
            }
            previous.Enqueue(line[i]);
            if (previous.Count > p + 1) previous.Dequeue();
            changes[i] = data.AsSpan(start, i - start + 1).IndexOfAnyExcept(data[start]) < 0
                ? 0 : line[i] - previous.Peek();
        }
        var expected = new JMA { Length = q, Phase = 100 }.Execute(changes);
        Compare(Run(data, n, p, q), expected, $"chain {n}/{p}/{q}");
        Check(data.SequenceEqual(original), "source unchanged");
    }
}
Check(new JFatlSpeed() is { Length: 8, MOMPeriod: 1, Smooth: 2 }, "defaults");
try { new JFatlSpeed().Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
foreach (var (n, p, q) in new[] { (0, 1, 1), (21, 1, 2), (8, 0, 1), (8, 51, 2), (8, 1, 0), (8, 1, 21) })
{
    try { Run([1], n, p, q); throw new Exception("range"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Compare(Run([]), [], "empty");
Compare(Run([10]), [0], "one");
Compare(Run([10, 8, 7, 9, 15]), [0, -2, -1, 2, 6], "short");
Compare(Run([10, 8, 7, 9, 15], 8, 3), [0, -2, -3, -1, 7], "total, not per bar");
Compare(Run([1, 2, double.NaN, 20, 18, double.PositiveInfinity, double.NegativeInfinity, -3, 0], 1, 50, 20),
    [0, 1, double.NaN, 0, -2, double.NaN, double.NaN, 0, 3], "reset");
foreach (int n in new[] { 1, 8, 20 })
foreach (int p in new[] { 1, 10, 50 })
foreach (double price in new[] { -12.02, 0, 0.00001, 50000, 1e15 })
{
    var flat = Enumerable.Repeat(price, 1024).ToArray();
    Check(Run(flat, n, p, 20).All(x => x == 0), "constant prefix, including bar 40");
}

var step = new double[122];
step[39] = 100;
var first = Run(step);
Check(first.Take(39).All(x => x == 0), "no future prices");
Compare(first.Skip(39).Take(3).ToArray(),
    [43.6040945, 36.58689069 - 43.6040945, 24.60452079 - 36.58689069], "FATL impulse");
var data = Enumerable.Range(0, 685).Select(i => i switch
{
    156 or 157 => double.NaN, 320 => double.PositiveInfinity,
    >= 321 and <= 440 => 50000.0, _ => 99 + i * 0.3 + Math.Sin(i * 0.167) * 11
}).ToArray();
Matrix(data);
Matrix(Enumerable.Range(0, 320).Select(i => i * 0.25).ToArray());
Matrix(step);
foreach (var (n, p, q) in new[] { (8, 1, 2), (1, 1, 1), (20, 50, 20), (5, 10, 3) })
{
    var full = Run(data, n, p, q);
    for (int len = 0; len < data.Length; ++len)
        Compare(Run(data[..len], n, p, q), full.Take(len).ToArray(), "closed bars");
}
var big = Enumerable.Range(0, 250000).Select(i => Math.Sin(i * 0.02) + 10).ToArray();
Check(Run(big).All(double.IsFinite), "long history");
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    double[] Series(string name) => file.RootElement.GetProperty(name).EnumerateArray().Select(v => v.GetDouble()).ToArray();
    var bars = Series("BarC");
    Matrix(bars);
    int index = 0;
    foreach (var (n, p, q) in new[] { (8, 1, 2), (1, 1, 1), (20, 50, 20), (5, 10, 3) })
        Compare(Run(bars, n, p, q), Series("Speed" + index++), "Lab JFatl, Momentum and JMA");
    Console.WriteLine($"Lab bars={bars.Length}, {index} chains.");
}
Console.WriteLine($"JFatlSpeed passed {checks} checks.");
