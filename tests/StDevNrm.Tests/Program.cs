using System.Text.Json;
using TSLabIndicators;

int checks = 0;
var block = new StDevNrm();
if (block.StdPeriod != 10 || block.NormalizationPeriod != 10)
    throw new Exception("defaults");

IList<double> Run(double[] data, int n = 10, int m = 10)
{
    block.StdPeriod = n;
    block.NormalizationPeriod = m;
    var output = block.Execute(data);
    if (output.Count != data.Length) throw new Exception("length");
    return output;
}

void Check(double value, double expected, string id)
{
    if (!value.Equals(expected) &&
        (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > 1e-8))
        throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    if (value is < 0 or > 100 || (expected is 0 or 100 && value != expected))
        throw new Exception($"{id}: outside the scale or inexact endpoint");
    ++checks;
}

// Reference: recompute each mean, then sum the squared residuals. Use all
// available values during warm-up, without carrying state across gaps.
void Verify(double[] input)
{
    var sd = new double[input.Length];
    for (int n = 1; n <= 30; n++)
    {
        for (int i = 0; i < input.Length; i++)
        {
            int k = Math.Min(i + 1, n);
            decimal mean = 0, squares = 0;
            for (int j = i + 1 - k; j <= i; j++) mean += (decimal)input[j];
            mean /= k;
            for (int j = i + 1 - k; j <= i; j++)
            {
                decimal diff = (decimal)input[j] - mean;
                squares += diff * diff;
            }
            sd[i] = k == 1 ? 0 : Math.Sqrt((double)(squares / (k - 1)));
        }
        for (int m = 1; m <= 30; m++)
        {
            var output = Run(input, n, m);
            for (int i = 0; i < input.Length; i++)
            {
                double low = sd[i], high = sd[i];
                for (int j = Math.Max(0, i - m + 1); j < i; ++j)
                {
                    low = Math.Min(low, sd[j]);
                    high = Math.Max(high, sd[j]);
                }
                double expected = high == low ? 50 : 100 * ((sd[i] - low) / (high - low));
                Check(output[i], expected, "reference");
            }
        }
    }
}

Run([]);
double[] simple = [1, 2, 3, 4, 5, 5, 5, 5, 5];
double[] expected = [50, 100, 100, 100, 50, 0, 0, 0, 50];
var shortSeries = Run(simple, 3, 3);
for (int i = 0; i < simple.Length; i++) Check(shortSeries[i], expected[i], "short");
foreach (double price in new[] { 0, 50.3, -33.127, 1e250, 1e-250 })
    foreach (var t in Run(Enumerable.Repeat(price, 96).ToArray())) Check(t, 50, "flat");
foreach (double[] sample in new[]
{
    Enumerable.Range(0, 91).Select(i => (501021 + i % 2) / 10d).ToArray(),
    Enumerable.Range(0, 91).Select(i => (501021 + i) / 10d).ToArray(),
    Enumerable.Range(0, 91).Select(i => 1e10 + i % 2).ToArray(),
    Enumerable.Range(0, 91).Select(i => 1e180 * (i % 2)).ToArray(),
    Enumerable.Range(0, 91).Select(i => 1e-250 * (i % 2)).ToArray()
})
    foreach (double x in Run(sample).Skip(18)) Check(x, 50, "equal spread");
var almost = Run([0, 1, 0, 1.000000000001, 0, 1], 2, 3);
Check(almost[3], 100, "real increase");
Check(almost[5], 0, "real decrease");
var jump = new double[70];
jump[22] = 100;
var shock = Run(jump);
Check(shock[22], 100, "jump");
Check(shock[31], 50, "same spike across windows");
Check(shock[32], 0, "spike leaves");
Check(shock[41], 50, "back to flat");
Check(Run([0, double.MaxValue, -double.MaxValue], 2, 2)[2], 100, "extreme");
// A full permutation and the original have exactly the same dispersion.
var pattern = new[] { 105.3, 104.7, 105.2, 103.8, 104.1 };
var ordered = Enumerable.Range(0, 100).Select(i => pattern[i % pattern.Length]).ToArray();
foreach (var value in Run(ordered, 5, 5).Skip(8)) Check(value, 50, "permutation");
foreach (var value in Run(ordered.Select(x => x * 1e8).ToArray(), 5, 5).Skip(8))
    Check(value, 50, "wide");
var rng = new Random(191);
var series = Enumerable.Range(0, 320).Select(_ => rng.Next(-250, 900) / 100d).ToArray();
var copy = series.ToArray();
Verify(series);
var full = Run(series);
for (int i = 1; i < series.Length; ++i)
    if (!Run(series[..i]).SequenceEqual(full.Take(i))) throw new Exception("prefix");
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var split = Run([.. series, gap, .. series]);
    Check(split[series.Length], double.NaN, "gap");
    if (!split.Take(series.Length).SequenceEqual(full) ||
        !split.Skip(series.Length + 1).SequenceEqual(full)) throw new Exception("reset");
}
if (!series.SequenceEqual(copy)) throw new Exception("mutation");
if (!Run(series, 0, 99).SequenceEqual(Run(series, 1, 30)) ||
    !Run(series, 31, 10).SequenceEqual(Run(series, 30, 10))) throw new Exception("limits");
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(data.RootElement.GetProperty("BarC").EnumerateArray().Select(b => b.GetDouble()).ToArray());
}
Console.WriteLine($"StDevNrm: {checks} checks passed.");
