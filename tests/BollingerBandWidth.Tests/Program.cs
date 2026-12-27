using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}

// Independent reference: sum the prices in decimal, then compute the two bands
// from deviations around their arithmetic mean. Rebuild each comparison window.
void Verify(double[] prices, int period, int norm, double multiplier)
{
    var block = new BollingerBandWidth { BBPeriod = period, NormPeriod = norm, StdDeviation = multiplier };
    var input = prices.ToArray();
    var actual = block.Execute(input);
    Check(actual.Count == prices.Length && prices.SequenceEqual(input), "Source or count changed");
    var history = new List<double>();
    int start = 0;
    for (int i = 0; i < prices.Length; ++i)
    {
        if (!double.IsFinite(prices[i])) start = i + 1;
        var sample = prices[Math.Max(start, i + 1 - period)..(i + 1)].Select(p => (decimal)p).ToArray();
        decimal mean = sample.Length == 0 ? 0 : sample.Average();
        if (mean == 0)
        {
            Check(double.IsNaN(actual[i]), $"Expected gap at {i}");
            history.Clear();
            continue;
        }
        decimal variance = sample.Sum(x => (x - mean) * (x - mean)) / sample.Length;
        double radius = multiplier * Math.Sqrt((double)variance);
        double width = 100 * (radius + radius) / (double)mean;
        double expected = width;
        history.Add(width);
        if (norm != 0)
        {
            var window = history.TakeLast(norm).ToArray();
            double min = window.Min(), max = window.Max();
            expected = max == min ? 50 : 100 * (width - min) / (max - min);
        }
        Check(Math.Abs(actual[i] - expected) <= 2e-8 * Math.Max(1, Math.Abs(expected)),
            $"Period {period}/{norm}, k={multiplier}, bar {i}: expected {expected:R}, got {actual[i]:R}");
        Check(norm == 0 || actual[i] is >= 0 and <= 100, "Normalization range");
    }
}

var defaults = new BollingerBandWidth();
Check(defaults is { BBPeriod: 20, StdDeviation: 2, NormPeriod: 0 }, "Defaults");
Check(defaults.Execute(Array.Empty<double>()).Count == 0, "Empty input");
var tiny = defaults.Execute(new[] { 1e12, 1e12 + 0.0009765625 });
Check(Math.Abs(tiny[1] - 400 * 0.00048828125 / (1e12 + 0.00048828125)) < 1e-27, "Tiny price change");
var random = new Random(124);
var data = Enumerable.Range(0, 1100).Select(i => 25000 + random.Next(-9000, 9001) / 10.0).ToArray();
var gaps = new[] { double.NaN, 0, 12, 8, 3, 0, double.PositiveInfinity, 8, -8, 3, -9, 1, double.NegativeInfinity, 7 };
foreach (var p in new[] { 1, 2, 10, 15, 20, 25, 30, 40 })
foreach (var norm in new[] { 0, 1, 10, 50, 100 })
foreach (var factor in new[] { 1, 2, 2.5, 5 })
{
    Verify(data, p, norm, factor);
    Verify(gaps, p, norm, factor);
    Verify(Enumerable.Repeat(100d, 147).ToArray(), p, norm, factor);
    Verify(new double[147], p, norm, factor);
    Verify(Enumerable.Range(0, 160).Select(i => i % 2 == 0 ? 1d : -1d).Append(8d).ToArray(), p, norm, factor);
    Verify(Enumerable.Range(0, 181).Select(i => i == 51 ? 30d : 12d).ToArray(), p, norm, factor);
}
foreach (int p in Enumerable.Range(10, 31))
foreach (int norm in Enumerable.Range(0, 11).Select(i => i * 10))
{
    var block = new BollingerBandWidth { BBPeriod = p, NormPeriod = norm };
    var full = block.Execute(data);
    foreach (var size in new[] { 1, p - 1, p, p + 1, 150, 500 })
        Check(full.Take(size).SequenceEqual(block.Execute(data[..size])), "Prefix changed");
    if (norm > 0)
    {
        block.StdDeviation = 5;
        Check(full.SequenceEqual(block.Execute(data)), "Multiplier changed normalized values");
    }
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(x => x.GetProperty("close").GetDouble()).ToArray();
    foreach (int p in Enumerable.Range(10, 31))
    foreach (int norm in new[] { 0, 10, 50, 100 })
        Verify(prices, p, norm, 2);
    Console.WriteLine($"{prices.Length} real bars");
}
Console.WriteLine($"Bollinger BandWidth: {checks} checks passed.");
