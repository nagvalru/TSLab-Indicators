using System.Text.Json;
using TSLabIndicators;

var block = new BollingerBandsThreeInputs();
int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}

void Near(double got, double expected, string label)
{
    bool ok = double.IsNaN(expected) ? double.IsNaN(got)
        : Math.Abs(got - expected) <= Math.Abs(expected) * 2e-13 + 1e-12;
    if (!ok) throw new Exception($"{label} expected {expected:R}, got {got:R}");
    checks++;
}

// Independent, direct calculation. All prices in these runs have up to
// four decimal places. Every bar uses this bar's center for the entire window.
void Verify(double[] price, double[] center, double[] periods, int mode, double k, double width)
{
    block.BandMode = mode;
    block.PeriodK = k;
    block.BandsDeviation = width;
    var y = block.Execute(price, center, periods);
    Check(y.Count == price.Length, "length");
    for (int i = 0; i < price.Length; i++)
    {
        double expected = center[i];
        if (mode != 0)
        {
            expected = double.NaN;
            if (double.IsFinite(center[i]) && double.IsFinite(periods[i]) && periods[i] > 0)
            {
                int n = (int)Math.Clamp(Math.Truncate(periods[i] * k), 1, i + 1);
                decimal sum = 0;
                bool valid = true;
                for (int j = i; j > i - n; j--)
                {
                    if (!double.IsFinite(price[j])) { valid = false; break; }
                    decimal delta = (decimal)price[j] - (decimal)center[i];
                    sum += delta * delta;
                }
                if (valid) expected = center[i] + (mode == 1 ? width : -width) * Math.Sqrt((double)(sum / n));
            }
        }
        Near(y[i], expected, $"bar {i}, mode {mode}, factor {k}, width {width}");
    }
}

Check(block.BandMode == 1 && block.PeriodK == 1 && block.BandsDeviation == 2, "defaults");
Check(block.Execute([], [], []).Count == 0, "empty");
foreach (int shortInput in new[] { 0, 1, 2 })
{
    try
    {
        block.Execute(shortInput == 0 ? [] : [3], shortInput == 1 ? [] : [2], shortInput == 2 ? [] : [1]);
        throw new Exception("accepted different lengths");
    }
    catch (ArgumentException) { checks++; }
}
Near(block.Execute([110], [100], [20])[0], 120, "single price");
Near(block.Execute([90, 100, 110], [20, 50, 100], [1, 1, 3])[2],
    100 + 2 * Math.Sqrt(200.0 / 3), "use all three prices and current center only");
Near(block.Execute([108, 108, 108, 108], [100, 100, 100, 100], [3.5, 3.5, 3.5, 3.5])[3],
    116, "three prices require divisor three");
Near(block.Execute([1, 1, 1], [1, 1, 1], [5, 5, 5])[2], 1, "flat");
Near(block.Execute([1e16, 1e16 + 2], [1e16, 1e16], [1, 2])[1] - 1e16, 2, "tiny move");
Near(block.Execute([1e200, -1e200], [0, 0], [1, 2])[1], 2e200, "large finite result");
Check(block.Execute([1e-220, -1e-220], [0, 0], [1, 2])[1] / 2e-220 is > 0.99999 and < 1.00001, "underflow");
double gap = double.NaN, inf = double.PositiveInfinity;
for (int mode = 0; mode <= 2; mode++)
{
    Verify([1, gap, 3, 5, 8, 1, inf, 2, 4, 6, 8, 1, 2, 3, 0],
           [0, 1, 2, 3, 4, gap, 6, 7, 8, 9, 0, 1, 2, 3, 4],
           [1, 1, 2, 2, 9, 1, 1, 0.2, 1, 3, 0, -1, inf, gap, double.MaxValue], mode, 1.5, 2);
}

var rng = new Random(120);
double[] prices = Enumerable.Range(0, 513).Select(_ => rng.Next(-9000, 9001) / 100.0).ToArray();
double[] means = prices.Select(_ => rng.Next(-9000, 9001) / 100.0).ToArray();
double[] lengths = prices.Select(_ => rng.Next(1, 400) / 10.0).ToArray();
prices[94] = double.NaN;
prices[266] = double.PositiveInfinity;
means[123] = double.NaN;
lengths[365] = double.NaN;
foreach (int mode in new[] { 0, 1, 2 })
    for (int step = 2; step <= 18; step++)
        foreach (double width in new[] { 0.5, 2, 3 })
            Verify(prices, means, lengths, mode, step * 0.5, width);

// Cross the direct/grouped boundary in both directions. Missing values
// matter only if they belong to the window selected at that bar.
var longPrices = Enumerable.Range(0, 1300).Select(i => 48000 + (i % 79) * 0.125).ToArray();
var longCenters = longPrices.Select((v, i) => v - i % 8).ToArray();
var variable = longPrices.Select((_, i) => (i % 6) switch
    { 0 => 256d, 1 => 257d, 2 => 500.5, 3 => 1d, 4 => 1024d, _ => 40d }).ToArray();
longPrices[368] = double.NaN;
longCenters[258] = double.NaN;
foreach (int side in new[] { 1, 2 })
    Verify(longPrices, longCenters, variable, side, 1, 2);
var expectedLong = block.Execute(longPrices, longCenters, variable);
foreach (int n in new[] { 1, 255, 256, 257, 258, 259, 501, 1024, 1025 })
{
    var part = block.Execute(longPrices[..n], longCenters[..n], variable[..n]);
    for (int i = 0; i < n; i++) Check(part[i].Equals(expectedLong[i]), "prefix changed at the boundary");
}
Check(block.Execute(longPrices.ToList(), longCenters, variable).SequenceEqual(expectedLong), "non-array input");

if (args.Length > 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var p = doc.RootElement.GetProperty("Src").EnumerateArray().Select(e => e.GetProperty("close").GetDouble()).ToArray();
    var c = p.Select((_, i) => Math.Round(p.Skip(Math.Max(0, i - 19)).Take(Math.Min(i + 1, 20)).Average(), 4)).ToArray();
    foreach (var periods in new[] { p.Select(_ => 21.0).ToArray(), p.Select((_, i) => 1.5 + i % 53).ToArray() })
        foreach (int side in new[] { 0, 1, 2 })
            foreach (double k in new[] { 1, 1.5, 2.5, 9 })
                Verify(p, c, periods, side, k, 2);
}

block.BandMode = 1;
block.PeriodK = 1.5;
block.BandsDeviation = 2;
var full = block.Execute(prices, means, lengths);
for (int i = 1; i < prices.Length; i++)
{
    var part = block.Execute(prices[..i], means[..i], lengths[..i]);
    for (int j = 0; j < i; j++) Check(part[j].Equals(full[j]), "history changed");
}
Console.WriteLine($"BollingerBandsThreeInputs passed {checks} checks.");
