using System.Text.Json;
using TSLabIndicators;

var block = new RSquared();
if (block.RSQPeriod != 10) throw new Exception("Default period");
int checks = 0;
void Check(double value, double expected, double tolerance = 2e-12)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || value < 0 || value > 1 || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {value:R}");
    checks++;
}
IList<double> Run(double[] prices, int n = 10)
{
    block.RSQPeriod = n;
    var result = block.Execute(prices);
    if (result.Count != prices.Length) throw new Exception("Length");
    return result;
}

// Independent least-squares fit with intercept. Use the residual sum of
// squares in decimal arithmetic instead of the squared correlation.
void Verify(double[] prices)
{
    var copy = prices.ToArray();
    for (int n = 5; n <= 100; n++)
    {
        var line = Run(prices, n);
        decimal center = (n - 1) / 2m;
        decimal xx = n * (n * n - 1) / 12m;
        for (int i = 0; i < line.Count; i++)
        {
            if (i < n - 1)
            {
                Check(line[i], double.NaN);
                continue;
            }

            var window = prices.AsSpan(i - n + 1, n);
            decimal sum = 0, numerator = 0;
            for (int j = 0; j < n; j++)
            {
                decimal value = (decimal)window[j];
                sum += value;
                numerator += (j - center) * value;
            }
            decimal mean = sum / n, slope = numerator / xx;
            decimal total = 0, residual = 0;
            for (int j = 0; j < n; j++)
            {
                decimal difference = (decimal)window[j] - mean;
                decimal error = difference - (j - center) * slope;
                total += difference * difference;
                residual += error * error;
            }
            Check(line[i], total == 0 ? 0 : (double)(1 - residual / total));
        }
    }
    if (!copy.SequenceEqual(prices)) throw new Exception("Input mutation");
}

double[] rise = Enumerable.Range(0, 256).Select(i => 1e12 + i).ToArray();
for (int length = 0; length <= 11; length++)
{
    var line = Run(rise[..length]);
    for (int i = 0; i < length; i++) Check(line[i], i < 9 ? double.NaN : 1);
}
foreach (double scale in new[] { double.Epsilon, 1e-200, -1.0, 1e250 })
{
    double[] trend = Enumerable.Range(0, 201).Select(i => i * scale).ToArray();
    var line = Run(trend, 100);
    for (int i = 99; i < line.Count; i++) Check(line[i], 1);
}
double big = double.MaxValue;
Check(Run([-big, -big / 2, 0, big / 2, big], 5)[4], 1);
Check(Run([-big, -big / 2, 0, big / 2, big / 4], 5)[4],
      Run([-4, -2, 0, 2, 1], 5)[4]);
Check(Run([big, big, big, big, big], 5)[4], 0);
Check(Run([1, 2, 3, 2, 1], 5)[4], 0);
Check(Run([1, 2, 3, 4, 5], 0)[4], 1);
Check(Run(rise, 1000)[98], double.NaN);
Check(Run(rise, 1000)[99], 1);
var pulse = Enumerable.Repeat(100d, 224).ToArray();
pulse[100] = 105;
var signal = Run(pulse);
Check(signal[99], 0);
Check(signal[100], 3d / 11);
Check(signal[109], 3d / 11);
Check(signal[110], 0);
Verify(pulse);
Verify(Enumerable.Range(0, 256).Select(i => 100 + i % 23 - i % 9 + (i == 42 ? 100d : 0)).ToArray());
foreach (var gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var broken = rise.ToArray();
    broken[109] = gap;
    var recovered = Run(broken);
    for (int i = 9; i < broken.Length; i++)
        Check(recovered[i], i >= 109 && i < 119 ? double.NaN : 1);
}
for (int length = 96; length <= 115; length++)
{
    var prefix = Run(pulse[..length]);
    for (int i = 0; i < length; i++) Check(prefix[i], signal[i], 0);
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray());
}
Console.WriteLine($"RSquared: {checks} checks passed.");
