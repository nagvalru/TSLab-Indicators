using System.Text.Json;
using TSLabIndicators;

int checks = 0;
double maxError = 0;
void Require(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
void Equal(double actual, double expected, int n, int i, double tol = 1e-8)
{
    double error = Math.Abs(actual - expected);
    if (double.IsFinite(error)) maxError = Math.Max(maxError, error);
    if (double.IsNaN(expected) ? !double.IsNaN(actual) : !(error <= tol))
        throw new Exception($"n={n}, bar {i + 1}: {actual:R} vs {expected:R}");
    checks++;
}
void Throws<T>(Action run) where T : Exception
{
    try { run(); }
    catch (T) { checks++; return; }
    throw new Exception($"Expected {typeof(T).Name}");
}
IList<double> Run(double[] x, int n, int line, double k = 2) =>
    new StandardErrorBands { Length = n, BandsMultiplier = k, BandMode = line }.Execute(x);

// Solve the two normal equations independently, using decimal uncentered sums.
// Keep endpoints and errors separate so a zero endpoint still produces bands.
(double[] center, double[] error, double[] end) Reference(double[] x, int n)
{
    var center = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    var error = (double[])center.Clone();
    var end = (double[])center.Clone();
    var fitted = new decimal[x.Length];
    int count = 0;
    decimal sx = n * (n - 1) / 2m, sxx = n * (n - 1) * (2 * n - 1) / 6m;
    for (int i = 0; i < x.Length; ++i)
    {
        count = double.IsFinite(x[i]) ? count + 1 : 0;
        if (count < n) continue;
        decimal sy = 0, sxy = 0;
        for (int j = 0; j < n; ++j)
        {
            decimal v = (decimal)x[i - n + 1 + j];
            sy += v;
            sxy += j * v;
        }
        decimal b = (n * sxy - sx * sy) / (n * sxx - sx * sx);
        decimal a = (sy - b * sx) / n;
        decimal rss = 0;
        for (int j = 0; j < n; ++j)
        {
            decimal delta = (decimal)x[i - n + 1 + j] - a - b * j;
            rss += delta * delta;
        }
        end[i] = (double)(fitted[i] = a + b * (n - 1));
        if (count < n + 2) continue;
        center[i] = (double)((fitted[i] + fitted[i - 1] + fitted[i - 2]) / 3);
        error[i] = Math.Sqrt((double)(rss / (n - 2)));
    }
    return (center, error, end);
}
void Check(double[] x, int n)
{
    var original = (double[])x.Clone();
    var (center, error, end) = Reference(x, n);
    for (double k = 0.5; k <= 3; k += 0.5)
    {
        var mid = Run(x, n, 0, k);
        var up = Run(x, n, 1, k);
        var down = Run(x, n, 2, k);
        var width = new StandardErrorBandWidth { BandsPeriod = n, BandsMultiplier = k }.Execute(x);
        Require(mid.Count == x.Length && up.Count == mid.Count && down.Count == mid.Count, "Length");
        for (int i = 0; i < x.Length; ++i)
        {
            Equal(mid[i], center[i], n, i);
            Equal(up[i], center[i] + k * error[i], n, i);
            Equal(down[i], center[i] - k * error[i], n, i);
            if (!double.IsFinite(center[i])) continue;
            Require(down[i] <= mid[i] && mid[i] <= up[i], "Band order");
            if (Math.Abs(end[i]) > 1e-6)
                Equal(up[i] - down[i], width[i] * end[i] / 100, n, i);
        }
    }
    Require(original.SequenceEqual(x), "Source modified");
}
var defaults = new StandardErrorBands();
Require(defaults.Length == 21 && defaults.BandMode == 1 && defaults.BandsMultiplier == 2, "Defaults");
Throws<ArgumentNullException>(() => defaults.Execute(null!));
foreach (int m in new[] { -1, 3 }) Throws<ArgumentOutOfRangeException>(() => Run([], 21, m));
Throws<ArgumentOutOfRangeException>(() => Run([], 2, 0));
foreach (double k in new[] { 0, -1, double.NaN, double.PositiveInfinity })
    Throws<ArgumentOutOfRangeException>(() => Run([], 21, 1, k));
for (int n = 10; n <= 30; n++)
{
    foreach (int len in new[] { 0, 1, n - 1, n, n + 1, n + 2, 2 * n })
        Check(Enumerable.Repeat(100d, len).ToArray(), n);
    Check(new double[n * 3], n);
    foreach (int slope in new[] { -2, 2 })
        Check(Enumerable.Range(0, 90).Select(i => (double)(100 + i * slope)).ToArray(), n);
    var values = Enumerable.Range(0, 185).Select(i => -250.0 + ((i * 43) % 97) / 4.0).ToArray();
    values[44] = double.NaN;
    values[92] = double.PositiveInfinity;
    values[93] = double.NegativeInfinity;
    Check(values, n);
    foreach (var m in new[] { 0, 1, 2 })
    {
        var all = Run(values, n, m);
        for (int len = n - 1; len < values.Length; len++)
            Require(all.Take(len).SequenceEqual(Run(values[..len], n, m)), "Changed after append");
        var small = values.Select(x => double.IsFinite(x) ? x : 0).ToArray();
        var shifted = Run(small.Select(x => x + 1e12).ToArray(), n, m);
        var basis = Run(small, n, m);
        for (int i = n + 1; i < basis.Count; i++)
            Require(Math.Abs(shifted[i] - (1e12 + basis[i])) <= 0.00025, "Loss of precision");
    }
    var zero = new double[n + 2];
    zero[2] = 1; zero[3] = -2; zero[4] = 1;
    Check(zero, n);
    Require(Run(zero, n, 1).Last() > Run(zero, n, 2).Last(), "Zero endpoint with nonzero error");
}
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = data.RootElement.GetProperty("Src").EnumerateArray().Select(v => v.GetProperty("close").GetDouble()).ToArray();
    for (int n = 10; n <= 30; ++n) Check(close, n);
    Console.WriteLine($"Real bars per period: {close.Length}");
}
Console.WriteLine($"Standard Error Bands: {checks} checks passed, max absolute error {maxError:R}.");
