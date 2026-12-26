using System.Reflection;
using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

void Throws<T>(Action act) where T : Exception
{
    try { act(); }
    catch (T) { checks++; return; }
    throw new Exception("Expected " + typeof(T));
}

var h = new PearsonCorrelation();
Check(h.Depth == 50 && typeof(PearsonCorrelation).GetProperties().Single(
    p => p.IsDefined(typeof(HandlerParameter))).Name == "Depth", "Depth");
Throws<ArgumentOutOfRangeException>(() => h.Depth = 2);
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Throws<ArgumentNullException>(() => h.Execute([], null!));
Throws<ArgumentException>(() => h.Execute([2], []));
Throws<ArgumentException>(() => h.Execute([], [2]));
Check(h.Execute([], []).Count == 0, "empty");
h.Depth = int.MaxValue;
Check(h.Execute([1, 2], [4, 5]).All(v => v == 0), "short");
h.Depth = 3;
Throws<ArgumentException>(() => h.Execute([0, 1, double.NaN, 3], [1, 1, 2, 4]));
Throws<ArgumentException>(() => h.Execute([0, 1, 2, 3], [1, double.PositiveInfinity, 2, 4]));
var first = h.Execute([400, 1, 2, 3], [0, 2, 4, 6]);
Check(first.Take(3).All(v => v == 0) && Math.Abs(first[3] - 1) < 1e-14, "delayed first window");
Check(h.Execute([1, 1, 2, 3], [2, 1, -2, 1]).All(v => v == 0), "orthogonal");
Check(h.Execute([1, 1, 2, 3], [2, 4, 2, 0])[3] < -0.99999999999, "opposite");
Check(h.Execute([0, 1e15, 1, 2, 3], [0, 0, 2, 4, 6])[4] > 0.99999999999, "outlier left");
Check(h.Execute([1, 2, 3, 4, 5], [2, 3, .1, .1, .1])[4] == 0, "flat after move");

double Reference(double[] x, double[] y, int start, int n)
{
    // Independent two-pass calculation centered at the first pair.
    double mx = 0, my = 0;
    for (int i = start; i < start + n; i++)
    {
        mx += x[i] - x[start];
        my += y[i] - y[start];
    }
    double xx = 0, yy = 0, xy = 0;
    for (int i = start; i < start + n; i++)
    {
        double a = (x[i] - x[start]) - mx / n;
        double b = (y[i] - y[start]) - my / n;
        xx += a * a;
        yy += b * b;
        xy += a * b;
    }
    return xx == 0 || yy == 0 ? 0 : xy / Math.Sqrt(xx * yy);
}

void Test(double[] a, double[] b, int n, string key)
{
    h.Depth = n;
    var c = h.Execute(a, b);
    Check(c.Count == a.Length, key);
    var swapped = h.Execute(b, a);
    for (int i = 0; i < c.Count; i++)
    {
        double reference = i < n ? 0 : Reference(a, b, i - n + 1, n);
        Check(c[i] is >= -1 and <= 1 && Math.Abs(c[i] - reference) <= 1e-11 &&
              Math.Abs(c[i] - swapped[i]) <= 1e-12, key + " " + i);
    }
    foreach (int len in new[] { 1, n, n + 1, 2 * n - 1, 2 * n, 2 * n + 1, a.Length - 1 })
        if (len >= 0 && len < a.Length)
            Check(c.Take(len).SequenceEqual(h.Execute(a[..len], b[..len])), key + " prefix");
}

var random = new Random(46);
var x = Enumerable.Range(0, 2001).Select(i => 1e11 + .001 * random.NextDouble()).ToArray();
var y = Enumerable.Range(0, 2001).Select(i => Math.Sin(i / 10.0)).ToArray();
foreach (int n in new[] { 3, 4, 7, 19, 50, 100, 150, 200, 500, 2000, 2001, 2002 })
{
    Test(x, y, n, "large price level");
    Test(y, y.Select((v, i) => i % 100 == 0 ? 200d : 0d).ToArray(), n, "jump");
}

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    int count = 0;
    double max = 0;
    foreach (var item in file.RootElement.EnumerateArray())
    {
        double[] Values(string p) => item.GetProperty(p).Deserialize<double[]>()!;
        var name = item.GetProperty("key").GetString()!;
        double[] a = Values("x"), b = Values("y"), original = Values("r");
        Test(a, b, item.GetProperty("depth").GetInt32(), name);
        var actual = h.Execute(a, b);
        for (int i = 0; i < original.Length; i++)
        {
            double e = Math.Abs(original[i] - actual[i]);
            if (name != "large-base") max = Math.Max(max, e);
            Check(e < (name == "large-base" ? .00061 : 1e-11), name);
            count++;
        }
    }
    Console.WriteLine($"Original: {file.RootElement.GetArrayLength()} sets, {count} bars, max outside large-base {max:R}.");
}
Console.WriteLine($"PearsonCorrelation: {checks} checks passed.");
