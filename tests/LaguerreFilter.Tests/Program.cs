using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Require(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    ++checks;
}
void Close(double value, double expected, string label, double eps = 2e-10)
{
    Require(value == expected || double.IsNaN(value) && double.IsNaN(expected) ||
        double.IsFinite(value) && double.IsFinite(expected) && Math.Abs(value - expected) <= eps,
        $"{label}: expected {expected:R}, got {value:R}");
}

var filter = new LaguerreFilter();
Require(filter.Gamma == 0.7, "default");
Require(filter.Execute(Array.Empty<double>()).Count == 0, "empty");
try { filter.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
foreach (double gamma in new[] { -0.01, 1.01, double.NegativeInfinity, double.NaN, double.PositiveInfinity })
{
    try { new LaguerreFilter { Gamma = gamma }.Execute(new[] { 1.0 }); throw new Exception("range"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

var fir = new LaguerreFilter { Gamma = 0 };
Require(fir.Execute(new[] { 100d, 106, 106, 106, 106, 106 }).SequenceEqual(
    new[] { 100d, 101, 103, 105, 106, 106 }), "first price padding and settled value");
var ones = new LaguerreFilter { Gamma = 1 };
Require(ones.Execute(new[] { 12d, -7, 3, 0, 5 }).All(x => x == 12), "fixed at first");
// Reproduce both directions of the UpDown control with steps of 0.05.
double[] probe = { 12, 14, 11, 0, double.NaN, -5, 2, 6 };
double panel = 0.6;
for (int i = 0; i < 8; ++i) panel += 0.05;
Require(panel > 1, "reproduces panel drift beyond one");
for (int j = 20; j >= 0; --j, panel -= 0.05)
{
    var expected = new LaguerreFilter { Gamma = j / 20d }.Execute(probe);
    var actual = new LaguerreFilter { Gamma = panel }.Execute(probe);
    Require(actual.SequenceEqual(expected), $"panel step {j}, gamma {panel:R}");
}
foreach (double g in new[] { -1e-12, 1 + 1e-12 })
{
    try { new LaguerreFilter { Gamma = g }.Execute(probe); throw new Exception("range"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Require(!new LaguerreFilter { Gamma = 0.6 + 1e-12 }.Execute(probe).SequenceEqual(
    new LaguerreFilter { Gamma = 0.6 }.Execute(probe)),
    "preserve coefficient away from the rounding error");
double[] jump = Enumerable.Repeat(100d, 120).Concat(Enumerable.Repeat(120d, 1000)).ToArray();
double[] pulse = new double[301];
pulse[80] = 60;
double[] ramp = Enumerable.Range(0, 400).Select(i => 0.25 * i - 50).ToArray();
var rng = new Random(194);
double[] prices = Enumerable.Range(0, 360).Select(_ => 50 + rng.NextDouble()).ToArray();
var gaps = prices.ToArray();
gaps[0] = gaps[20] = double.NaN;
gaps[21] = gaps[^1] = double.PositiveInfinity;
gaps[87] = double.NegativeInfinity;
foreach (double g in Enumerable.Range(0, 11).Select(i => i / 10d).Concat(new[] { .01, .375, .73, .99999 }))
{
    var h = new LaguerreFilter { Gamma = g };
    foreach (double x in new[] { 0, 1e-8, -16.3, 100, 1e10 + 0.1 })
    {
        double[] steady = Enumerable.Repeat(x, 5000).ToArray();
        foreach (double y in h.Execute(steady)) Require(y == x, "flat");
    }
    foreach (double[] sample in new[] { jump, pulse, ramp, prices, gaps }) Check(sample, g);
    if (g <= .9) Require(h.Execute(jump)[^1] == 120, "settled after step");
    var full = h.Execute(gaps);
    for (int i = 1; i <= gaps.Length; ++i)
        Require(full.Take(i).SequenceEqual(h.Execute(gaps[..i])), "prefix");
    Require(full.Skip(88).SequenceEqual(h.Execute(gaps[88..])), "reset after a gap");
    Require(full.SequenceEqual(h.Execute(gaps)), "repeated calculation");
    if (args.Length != 0)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
        var bars = doc.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        Check(bars, g);
        if (g == 0)
        {
            var weighted = doc.RootElement.GetProperty("Weighted").EnumerateArray().Select(x => x.GetDouble()).ToArray();
            var line = h.Execute(bars);
            for (int i = 3; i < line.Count; ++i) Close(line[i], weighted[i], "SMA2 + SMA3", 1e-8);
        }
    }
}
Check(Enumerable.Range(0, 250000).Select(i => prices[i % prices.Length]).ToArray(), 0.7);
Console.WriteLine($"LaguerreFilter: {checks:N0} checks passed.");

void Check(double[] x, double gamma)
{
    var original = x.ToArray();
    var y = new LaguerreFilter { Gamma = gamma }.Execute(x);
    var cci = new LaguerreCCI { Gamma = gamma }.Execute(x);
    Require(x.SequenceEqual(original) && y.Count == x.Length, "source");
    int start = 0;
    double l0 = 0, l1 = 0, l2 = 0, l3 = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            Require(double.IsNaN(y[i]) && double.IsNaN(cci[i]), "gap");
            start = i + 1;
            continue;
        }
        // Independent, direct recurrence in price units with no difference states.
        if (i == start) l0 = l1 = l2 = l3 = x[i];
        double a = (1 - gamma) * x[i] + gamma * l0;
        double b = l0 + gamma * (l1 - a);
        double c = l1 + gamma * (l2 - b);
        l3 = l2 + gamma * (l3 - c);
        (l0, l1, l2) = (a, b, c);
        double expected = (a + 2 * b + 2 * c + l3) / 6;
        Close(y[i], expected, $"bar {i}, gamma {gamma}", 2e-10 + Math.Abs(expected) * 2e-12);
        Require(Math.Sign(cci[i]) == Math.Sign(x[i] - y[i]), $"CCI side on bar {i}");
        if (gamma == 0)
        {
            double At(int delay) => x[Math.Max(start, i - delay)];
            Close(y[i], (At(0) + 2 * At(1) + 2 * At(2) + At(3)) / 6, "FIR");
        }
    }
}
