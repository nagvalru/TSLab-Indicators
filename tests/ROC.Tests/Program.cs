using System.Text.Json;
using TSLabIndicators;

var block = new ROC();
if (block.Period != 15 || block.Smooth != 0 || block.Abs) throw new Exception("Defaults");
int checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {value:R}");
    checks++;
}
IList<double> Run(double[] prices, int period = 15, int smoothing = 0, bool absolute = false)
{
    block.Period = period;
    block.Smooth = smoothing;
    block.Abs = absolute;
    var result = block.Execute(prices);
    if (result.Count != prices.Length) throw new Exception("Length");
    return result;
}

// Check every possible pair of settings on both sides of zero. Compare
// percentage changes with decimal arithmetic and smoothing with the separate
// JMA block, including its initialization on runs separated by missing values.
void Verify(double[] prices)
{
    var copy = prices.ToArray();
    for (int period = 1; period <= 100; period++)
    foreach (bool absolute in new[] { false, true })
    {
        var raw = Run(prices, period, 0, absolute);
        for (int i = 0; i < prices.Length; i++)
        {
            double expected = double.NaN;
            if (i >= period && double.IsFinite(prices[i]) &&
                double.IsFinite(prices[i - period]) && prices[i - period] != 0)
            {
                decimal basePrice = (decimal)prices[i - period];
                expected = (double)(100m * ((decimal)prices[i] / basePrice - 1));
                if (absolute) expected = Math.Abs(expected);
            }
            Check(raw[i], expected, 2e-10);
        }

        for (int smooth = 1; smooth <= 20; smooth++)
        {
            var average = new JMA { Length = smooth, Phase = 0 }.Execute(raw);
            var result = Run(prices, period, smooth, absolute);
            for (int i = 0; i < prices.Length; i++) Check(result[i], average[i]);
        }
    }
    if (!prices.SequenceEqual(copy)) throw new Exception("Modified input");
}

double[] rise = Enumerable.Range(100, 220).Select(x => (double)x).ToArray();
for (int length = 0; length <= 16; length++)
{
    var line = Run(rise[..length], 15, 20);
    for (int i = 0; i < length; i++) Check(line[i], i < 15 ? double.NaN : 15);
}
Check(Run([50365, 50132.9], 1)[1], -0.4608358979450015, 1e-13);
Check(Run([2, 0, 3], 1)[1], -100);
Check(Run([2, 0, 3], 1)[2], double.NaN);
Check(Run([-2, -3], 1)[1], 50);
Check(Run([2, -3], 1, 0, true)[1], 250);
Check(Run([2, double.NaN, 3], 2)[2], 50);
Check(Run([double.Epsilon, double.MaxValue], 1)[1], double.NaN);
foreach (double scale in new[] { double.Epsilon, 1e-300, 1, 1e305, double.MaxValue })
{
    var line = Run([scale, -scale, scale], 1);
    Check(line[1], -200);
    Check(line[2], -200);
}
Check(Run([1, 2], -1, -3)[1], 100);
Check(Run(rise, 110, 30)[99], double.NaN);
Check(Run(rise, 110, 30)[100], 100);
var flat = Run(Enumerable.Repeat(50d, 330).ToArray(), 15, 10);
for (int i = 15; i < flat.Count; i++) Check(flat[i], 0);
double[] sample = Enumerable.Range(0, 503).Select(i => 100 + i % 23 - i % 5 + (i == 202 ? 45d : 0)).ToArray();
var baseline = Run(sample, 15, 10).ToArray();
foreach (int stop in new[] { 15, 16, 85, 86, 120, 203, 350, 501 })
{
    var prefix = Run(sample[..stop], 15, 10);
    for (int i = 0; i < stop; i++) Check(prefix[i], baseline[i]);
}
sample[88] = 0;
sample[210] = double.NaN;
sample[340] = double.PositiveInfinity;
sample[343] = double.NegativeInfinity;
var gaps = Run(sample, 15, 10);
Check(gaps[103], double.NaN);
Check(gaps[104], Run(sample)[104]);
Check(gaps[^1], Run(sample[344..], 15, 10)[^1]);
Verify(sample);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var closes = file.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    Verify(closes);
}
Console.WriteLine($"ROC: {checks} checks passed.");
