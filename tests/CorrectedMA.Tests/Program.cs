using TSLabIndicators;
using TSLab.Script.Handlers;
using System.Globalization;
using System.Diagnostics;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}
void Equal(double a, double b, string label)
{
    Check(a.Equals(b) || Math.Abs(a - b) <= 1e-10 * Math.Max(1, Math.Abs(b)), $"{label}: {a:R} != {b:R}");
}

// Deliberately independent implementation with plain windows and a fitted line.
static double[] Reference(double[] x, int n, int method)
{
    double[] y = new double[x.Length], basis = new double[x.Length];
    for (int i = 1; i < x.Length; i++)
    {
        int count = Math.Min(i, n);
        var window = x[(i - count + 1)..(i + 1)];
        double mean = window.Average();
        double middle = (count - 1) / 2.0;
        double slope = count == 1 ? 0 :
            window.Select((p, k) => (k - middle) * (p - mean)).Sum()
            / Enumerable.Range(0, count).Sum(k => Math.Pow(k - middle, 2));
        basis[i] = method switch
        {
            1 => i < 3 ? x[i] : (2 * x[i] + (n - 1) * basis[i - 1]) / (n + 1),
            2 when i < n => 0,
            2 when i > n => (x[(i - n)..i].Sum() - basis[i - 1] + x[i]) / n,
            3 => window.Select((p, k) => p * (k + 1)).Sum() / (count * (count + 1) / 2),
            4 => mean + slope * middle,
            _ => mean
        };
        if (i < n) { y[i] = basis[i]; continue; }
        double sd = Math.Sqrt(window.Sum(p => (p - mean) * (p - mean)) / (n - 1));
        double distance = basis[i] - y[i - 1];
        y[i] = Math.Abs(distance) <= sd ? y[i - 1] : basis[i] - sd * sd / distance;
    }
    return y;
}

var block = new CorrectedMA();
Check(block.Period == 30 && block.MaMethod == 0, "defaults");
try { block.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
var random = new Random(560);
var walk = Enumerable.Range(0, 360).Select(i => 100 + i * .01 + random.NextDouble()).ToArray();
double[][] cases = [
    [], [1], [1, 21, 22, 23], Enumerable.Repeat(50d, 140).ToArray(),
    Enumerable.Range(1, 120).Select(i => i * .01).ToArray(),
    Enumerable.Range(0, 132).Select(i => i < 64 ? 0d : 10).ToArray(),
    Enumerable.Range(0, 132).Select(i => i == 64 ? -400d : -50).ToArray(),
    walk, walk.Select(p => 1e8 + p).ToArray()
];
foreach (int n in new[] { 10, 11, 30, 50, 60 })
foreach (int m in Enumerable.Range(0, 5))
{
    var h = new CorrectedMA { Period = n, MaMethod = m };
    foreach (var x in cases)
    {
        var before = x.ToArray();
        var expected = Reference(x, n, m);
        var actual = h.Execute(x);
        Check(actual.Count == x.Length && before.SequenceEqual(x), "input");
        for (int i = 0; i < x.Length; ++i)
            Equal(actual[i], expected[i], $"{m}/{n}/{i}");
        foreach (int k in new[] { 0, 1, n - 1, n, n + 1, n + 3, 73, 118 }.Where(k => k < x.Length))
            Check(h.Execute(x[..k]).SequenceEqual(actual.Take(k)), "prefix");
        var scaled = h.Execute(x.Select(v => v / 1000).ToArray());
        for (int i = 0; i < x.Length; ++i) Equal(1000 * scaled[i], actual[i], "scale");
    }
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var extended = h.Execute([.. walk, gap, .. walk]);
        Check(double.IsNaN(extended[walk.Length]), "missing");
        Check(extended.Take(walk.Length).SequenceEqual(extended.Skip(walk.Length + 1)), "restart");
    }
    Check(h.Execute(walk).SequenceEqual(new CorrectedMA { Period = n, MaMethod = m }.Execute(walk)), "independent");
}

var small = cases[4];
double dev = new StDev { Period = 30 }.Execute(small)[30];
Equal(dev, Math.Sqrt(31 * 30 / 12d) / 100, "native sample deviation");
Check(double.IsNaN(Math.Sqrt(dev * dev * 29 / 30 - 1)), "original would lose the series");
var fixedSeries = block.Execute(small);
Check(fixedSeries.All(double.IsFinite), "finite even below unit variance");
Equal(fixedSeries[29], .16, "first bar skipped");
Equal(fixedSeries[30], .16, "correction holds");
Check(fixedSeries[^1] > .16, "eventual advance");
var edge = new CorrectedMA { Period = 10 }.Execute([0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 100, 100, 100, 100, 100, 100, 100, 100, 100, 100]);
Equal(edge[10], 0, "step initially held");
Equal(edge[^1], 100, "zero variance");
Check(block.Execute(walk).SequenceEqual(new CorrectedMA { MaMethod = 8 }.Execute(walk)), "fallback");
Check(new CorrectedMA { Period = 0 }.Execute(walk).SequenceEqual(new CorrectedMA { Period = 10 }.Execute(walk)), "lower bound");
Check(new CorrectedMA { Period = 100 }.Execute(walk).SequenceEqual(new CorrectedMA { Period = 60 }.Execute(walk)), "upper bound");
Console.WriteLine($"CorrectedMA OK, {checks} checks");
var input = Enumerable.Range(0, 100000).Select(i => walk[i % walk.Length]).ToArray();
for (int i = 0; i < 8; ++i) block.Execute(input);
var sw = Stopwatch.StartNew();
long allocation = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 20; ++i) GC.KeepAlive(block.Execute(input));
long bytes = GC.GetAllocatedBytesForCurrentThread() - allocation;
Console.WriteLine($"100000 bars {sw.Elapsed.TotalMilliseconds / 20:F3} ms, {bytes / 20} bytes");
