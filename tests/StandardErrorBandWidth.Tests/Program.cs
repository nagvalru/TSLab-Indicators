using System.Text.Json;
using TSLabIndicators;

int checks = 0;
double maximum = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}

void Reject(Action run)
{
    try { run(); }
    catch (ArgumentException) { checks++; return; }
    throw new Exception("Invalid argument accepted.");
}

void Compare(IList<double> actual, IList<double> reference, string label, double tolerance = 1e-8)
{
    Check(actual.Count == reference.Count, label + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (double.IsNaN(actual[i]) && double.IsNaN(reference[i])) { checks++; continue; }
        double error = Math.Abs(actual[i] - reference[i]);
        if (!double.IsFinite(error) || error > tolerance)
            throw new Exception($"{label} bar {i}: {actual[i]:R} vs {reference[i]:R}, diff {error:R}");
        maximum = Math.Max(maximum, error);
        checks++;
    }
}

// Solve the two normal equations with decimal sums and uncentered indices.
// Use a second pass for the residuals, independent of production's shifted data.
static double[] Raw(IList<double> source, int period)
{
    var width = new double[source.Count];
    decimal n = period, sx = n * (n - 1) / 2, sxx = sx * (2 * n - 1) / 3;
    int count = 0;
    for (int i = 0; i < source.Count; i++)
    {
        count = double.IsFinite(source[i]) ? count + 1 : 0;
        width[i] = double.NaN;
        if (count < period) continue;
        decimal sy = 0, sxy = 0;
        int first = i - period + 1;
        for (int j = 0; j < period; j++)
        {
            decimal y = (decimal)source[first + j];
            sy += y;
            sxy += j * y;
        }
        decimal b = (n * sxy - sx * sy) / (n * sxx - sx * sx);
        decimal a = (sy - b * sx) / n;
        decimal end = a + b * (n - 1);
        if (end == 0) continue;
        decimal sum = 0;
        for (int j = 0; j < period; j++)
        {
            decimal diff = (decimal)source[first + j] - (a + b * j);
            sum += diff * diff;
        }
        width[i] = 200 * Math.Sqrt((double)(sum / (n - 2))) / (double)end;
    }
    return width;
}

static double[] Scale(double[] values, int n)
{
    var recent = new Queue<double>();
    return values.Select(x =>
    {
        if (!double.IsFinite(x)) { recent.Clear(); return double.NaN; }
        recent.Enqueue(x);
        if (recent.Count > n) recent.Dequeue();
        double min = recent.Min(), max = recent.Max();
        return max == min ? 50 : 100 * (x - min) / (max - min);
    }).ToArray();
}

var block = new StandardErrorBandWidth();
Check(block is { BandsPeriod: 20, BandsMultiplier: 1, NormPeriod: 0, Smooth: 0, SmoothPhase: 0 }, "Defaults");
Check(block.Execute([]).Count == 0, "Empty input");
Reject(() => block.Execute(null!));
Reject(() => new StandardErrorBandWidth { BandsPeriod = 2 }.Execute([1, 2]));
Reject(() => new StandardErrorBandWidth { NormPeriod = -1 }.Execute([]));
Reject(() => new StandardErrorBandWidth { Smooth = -1 }.Execute([]));
foreach (var factor in new[] { -1, 0, double.NaN, double.PositiveInfinity })
    Reject(() => new StandardErrorBandWidth { BandsMultiplier = factor }.Execute([]));

var data = Enumerable.Range(0, 291).Select(i => 2100 + i / 4.0 + ((i * 197 + i * i) % 317) / 16.0).ToArray();
for (int n = 10; n <= 40; ++n)
{
    block = new StandardErrorBandWidth { BandsPeriod = n };
    foreach (var slope in new[] { -2, 0, 2 })
    {
        var line = Enumerable.Range(0, 3 * n).Select(i => 1000.0 + slope * i).ToArray();
        foreach (int length in new[] { 1, n - 1, n, n + 1, 2 * n - 1, 3 * n })
        {
            var v = block.Execute(line[..length]);
            Check(v.Count == length && v.Take(n - 1).All(double.IsNaN) && v.Skip(n - 1).All(x => x == 0),
                $"Straight line, n={n}, length={length}");
        }
        block.NormPeriod = 50;
        Check(block.Execute(line).Skip(n - 1).All(x => x == 50), "Flat range");
        block.NormPeriod = 0;
    }
    // Cancel the endpoint weights of three nonzero observations exactly.
    // Residuals are nonzero, but the percentage has no denominator.
    for (int j = 1; j < n - 1; j++)
    {
        var singular = new double[n];
        singular[0] = singular[j] = 2 * n - 1;
        singular[^1] = 2 * (n - 2) - 3 * j;
        Check(double.IsNaN(block.Execute(singular)[^1]), "Zero fitted endpoint");
    }
    var raw = Raw(data, n);
    foreach (var norm in new[] { 0, 50, 60, 70, 80, 90, 100 })
    {
        block.NormPeriod = norm;
        var normalized = norm == 0 ? raw : Scale(raw, norm);
        for (int k = 1; k <= 6; k++)
        {
            block.BandsMultiplier = k / 2.0;
            var expected = norm == 0 ? raw.Select(v => v * k / 2).ToArray() : normalized;
            Compare(block.Execute(data), expected, $"Period={n} multiplier={k / 2.0} normalization={norm}");
        }
    }
}

block = new StandardErrorBandWidth();
var gap = (double[])data.Clone();
gap[35] = double.NaN;
gap[143] = double.NegativeInfinity;
var zero = Enumerable.Range(0, 20).Select(i => i - 19.0).ToArray();
var crossing = data[..87].Concat(zero).Concat(data[107..]).ToArray();
Check(double.IsNaN(block.Execute(zero)[19]), "Zero endpoint");
Check(block.Execute(new double[45]).All(double.IsNaN), "All zero");
var signed = data.Select(v => -v).ToArray();
Compare(block.Execute(signed), Raw(signed, 20), "Negative endpoint");
foreach (int norm in new[] { 0, 50 })
{
    block.NormPeriod = norm;
    block.Smooth = 0;
    foreach (var prices in new[] { gap, crossing, signed })
    {
        var raw = Raw(prices, 20);
        Compare(block.Execute(prices), norm == 0 ? raw : Scale(raw, norm), "Gap, zero or negative denominator");
    }
    Check(double.IsNaN(block.Execute(crossing)[106]), "Undefined value must survive normalization");
    var before = block.Execute(gap);
    for (int smooth = 1; smooth <= 30; smooth++)
    {
        block.Smooth = smooth;
        for (int phase = -100; phase <= 100; phase += 25)
        {
            block.SmoothPhase = phase;
            var jma = new JMA { Length = smooth, Phase = phase };
            Compare(block.Execute(gap), jma.Execute(before), "JMA after gap", 0);
        }
    }
    block.Smooth = 7;
    var all = block.Execute(gap);
    for (int i = 1; i <= gap.Length; i++)
        Check(block.Execute(gap[..i]).SequenceEqual(all.Take(i)), $"Closed values changed at {i}");
}

// Near a large base, subtracting rounded band values can erase the entire width.
var small = Enumerable.Range(0, 40).Select(i => i * 0.125 + (i == 20 ? 1.0 / 1024 : 0)).ToArray();
var big = small.Select(v => 1e12 + v).ToArray();
var high = new StandardErrorBandWidth { BandsPeriod = 40 }.Execute(big)[^1];
double expectedHigh = Raw(small, 40)[^1] * (4.875 + 44.0 / (40 * 41 * 1024)) / (1e12 + 4.875 + 44.0 / (40 * 41 * 1024));
Check(high > 0 && Math.Abs(high / expectedHigh - 1) < 1e-9, "Small residuals at high prices");

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(b => b.GetProperty("close").GetDouble()).ToArray();
    Check(prices.Length > 40, "Insufficient real data");
    for (int n = 10; n <= 40; n++)
    {
        var reference = Raw(prices, n);
        block = new StandardErrorBandWidth { BandsPeriod = n };
        Compare(block.Execute(prices), reference, $"Real series {n}");
        block.NormPeriod = 50;
        Compare(block.Execute(prices), Scale(reference, 50), $"Real normalized {n}");
    }
    Console.WriteLine($"Real data: {prices.Length} bars per period, periods 10 to 40.");
}
Console.WriteLine($"Standard Error Band Width: {checks} checks passed, max absolute error {maximum:R}.");
