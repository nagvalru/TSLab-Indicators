using System.Text.Json;
using TSLabIndicators;

var defaults = new PercentOffsetSma();
if (defaults.Period != 20 || defaults.K != 5 || defaults.Sign != 1)
    throw new Exception("Defaults");

int checks = 0;
void Check(double[] values, int period, int k, int sign, bool prefixes = false)
{
    var ind = new PercentOffsetSma { Period = period, K = k, Sign = sign };
    var original = (double[])values.Clone();
    var actual = ind.Execute(values);
    if (actual.Count != values.Length || !original.SequenceEqual(values))
        throw new Exception("Length or input changed");
    for (int i = 0; i < values.Length; i++)
    {
        var window = original[Math.Max(0, i - period + 1)..(i + 1)];
        double expected = double.NaN;
        if (window.All(double.IsFinite))
        {
            decimal mean = window.Average(x => (decimal)x);
            expected = (double)(mean + sign * mean * k / 100m);
        }
        if (double.IsNaN(expected) ? !double.IsNaN(actual[i])
            : !double.IsFinite(actual[i]) || Math.Abs(expected - actual[i]) > 1e-12 * Math.Max(1, Math.Abs(expected)))
            throw new Exception($"Bar {i}, period {period}, K={k}, sign={sign}: {actual[i]:R} vs {expected:R}");
        if (prefixes && !actual[i].Equals(ind.Execute(values[..(i + 1)])[^1]))
            throw new Exception("Changed after appending bars");
        ++checks;
    }
}

Check([], 20, 5, 1);
Check([100], 20, 5, 1);
Check([1e16, 1, -1e16, 1, 2, 3, 5, 4], 5, 5, 1, true);
var constant = Enumerable.Repeat(100d, 21).ToArray();
if (defaults.Execute(constant[..20])[^1] != 105) throw new Exception("First full average");
var gap = Enumerable.Range(0, 100).Select(i => i == 22 ? double.NaN : 10d + i).ToArray();
var result = defaults.Execute(gap);
if (!double.IsNaN(result[41]) || result[42] != 44.625) throw new Exception("Gap recovery");
var large = new PercentOffsetSma { Sign = 0 }.Execute(Enumerable.Repeat(double.MaxValue, 22).ToArray());
if (large.Any(v => v != double.MaxValue)) throw new Exception("Overflow in mean");
var sample = Enumerable.Range(0, 216).Select(i => i switch
{
    22 => double.NaN, 57 => double.PositiveInfinity, 90 => double.NegativeInfinity,
    < 20 => 0d, 150 => 50000d, _ => (i % 19 - 8) * 0.125
}).ToArray();
foreach (int sign in new[] { -1, 0, 1 })
{
    for (int period = 5; period <= 100; period++)
        Check(sample, period, period, sign);
    for (int k = 1; k <= 100; k++)
        Check(constant, 20, k, sign);
    foreach (int p in new[] { 5, 20, 50, 100 })
    {
        Check(gap, p, 5, sign, true);
        Check(sample, p, 100, sign, true);
        Check([-1, -3, 0, 5, -2, 2], p, 99, sign);
    }
}
foreach (var ind in new[] { new PercentOffsetSma { Period = 0 }, new PercentOffsetSma { Sign = 2 },
    new PercentOffsetSma { K = -1 }, new PercentOffsetSma { K = 101 }, new PercentOffsetSma { Sign = -2 } })
{
    try { ind.Execute(constant); throw new Exception("Expected parameter error"); }
    catch (ArgumentOutOfRangeException) { }
}
int bars = 0;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var rows = data.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    bars = rows.Length;
    if (bars < 100) throw new Exception("Insufficient data");
    foreach (string key in new[] { "close", "volume" })
    {
        var values = rows.Select(q => q.GetProperty(key).GetDouble()).ToArray();
        foreach (int p in new[] { 5, 20, 50, 100 })
        foreach (int k in new[] { 1, 5, 50, 100 })
        foreach (int sign in new[] { -1, 0, 1 })
            Check(values, p, k, sign);
    }
}
Console.WriteLine($"PercentOffsetSma passed {checks} values, real bars {bars}.");
