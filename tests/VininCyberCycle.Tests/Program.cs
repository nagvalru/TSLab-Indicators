using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
var handler = new VininCyberCycle();
Require(handler.Alpha == .01 && handler.Betta == .01, "Defaults");
double[] Run(double[] input, int a = 1, int b = 1)
{
    handler.Alpha = a / 100.0;
    handler.Betta = b / 100.0;
    var output = handler.Execute(input);
    Require(output.Count == input.Length, "Length");
    return output.ToArray();
}

// A direct four-price smoother and second-order recurrence, in decimal
// arithmetic. Test inputs to this reference are within decimal range.
double[] Reference(double[] input, int a, int b)
{
    var expected = new double[input.Length];
    var prices = new List<decimal>();
    var averages = new List<decimal>();
    var cycles = new List<decimal>();
    decimal alpha = a / 100m, gain = (1 - alpha / 2) * (1 - alpha / 2);
    for (int i = 0; i < expected.Length; ++i)
    {
        expected[i] = double.NaN;
        if (!double.IsFinite(input[i]))
        {
            prices.Clear();
            averages.Clear();
            cycles.Clear();
            continue;
        }
        prices.Add((decimal)input[i]);
        if (prices.Count < 3) continue;
        if (prices.Count >= 4)
            averages.Add((prices[^1] + 2 * prices[^2] + 2 * prices[^3] + prices[^4]) / 6);
        decimal value = prices.Count <= 6
            ? (prices[^1] - 2 * prices[^2] + prices[^3]) / 4
            : gain * (averages[^1] - 2 * averages[^2] + averages[^3])
              + 2 * (1 - alpha) * cycles[^1] - (1 - alpha) * (1 - alpha) * cycles[^2];
        cycles.Add(value);
        double z = (double)(value * b / 100m);
        double t = Math.Exp(-2 * Math.Abs(z));
        expected[i] = Math.Sign(z) * 100 * (1 - t) / (1 + t);
    }
    return expected;
}
void Verify(double[] input, int a, int b)
{
    var original = (double[])input.Clone();
    var values = Run(input, a, b);
    var reference = Reference(input, a, b);
    Require(input.SequenceEqual(original), "Mutated input");
    for (int i = 0; i < values.Length; ++i)
    {
        bool ok = double.IsNaN(reference[i]) ? double.IsNaN(values[i])
            : Math.Abs(values[i]) <= 100 && Math.Abs(values[i] - reference[i]) < 1e-8;
        if (!ok)
            throw new InvalidOperationException($"Mismatch at {i}, {a}/{b}: {values[i]:R} vs {reference[i]:R}");
        ++checks;
    }
}

var series = Enumerable.Range(0, 670).Select(i => 50000 + ((i * 13) % 103) / 8.0 - i / 2.0).ToArray();
for (int n = 0; n < 16; ++n) Verify(series[..n], 1, 1);
foreach (int a in Enumerable.Range(1, 10))
foreach (int b in Enumerable.Range(1, 10)) Verify(series, a, b);
var signal = Run(series);
foreach (int k in new[] { 1, 2, 3, 5, 6, 7, 8, 80, 320, 669 })
    Require(Run(series[..k]).SequenceEqual(signal.Take(k)), "Closed prefix");
Require(Run(series.Select(x => x - 50000).ToArray()).SequenceEqual(signal), "Price translation");
Require(Run(series.Select(x => -x).ToArray()).SequenceEqual(signal.Select(x => -x)), "Odd symmetry");
var larger = Run(series, 1, 10);
for (int i = 2; i < series.Length; ++i)
    Require(Math.Sign(signal[i]) == Math.Sign(larger[i]) && Math.Abs(signal[i]) <= Math.Abs(larger[i]), "Scale");
foreach (double level in new[] { 0, 100, -50000, 50000, double.MaxValue })
{
    var flat = Run(Enumerable.Repeat(level, 2500).ToArray());
    Require(flat.Take(2).All(double.IsNaN) && flat.Skip(2).All(x => x == 0), "Flat input");
}
Require(Run(Enumerable.Range(0, 2000).Select(i => 100d + i).ToArray()).Skip(2).All(x => x == 0), "Linear ramp");
Require(Run([0, 0, 1e-18])[2] > 0, "Tiny signal");
foreach (double level in new[] { 50000, -50000, double.MaxValue, -double.MaxValue })
{
    var step = new double[480];
    Array.Fill(step, level, 40, 440);
    var y = Run(step, 10, 10);
    Require(y[40] == Math.Sign(level) * 100 && y.Skip(2).All(double.IsFinite), "Jump");
    if (Math.Abs(level) == 50000) Verify(step, 10, 10);
}
var extreme = Enumerable.Range(0, 2000).Select(i => i % 2 == 0 ? double.MaxValue : -double.MaxValue).ToArray();
Require(Run(extreme).Skip(2).All(x => double.IsFinite(x) && Math.Abs(x) <= 100), "Opposite extremes");
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var interrupted = (double[])series.Clone();
    interrupted[40] = gap;
    Verify(interrupted, 1, 1);
    var y = Run(interrupted);
    Require(y[40..43].All(double.IsNaN) && y[41..].SequenceEqual(Run(series[41..])), "Restart after gap");
}
Verify([1, 2, 4, double.NaN, double.NaN, 5, 6, 0, 7, 8, 1, 3, 5], 10, 10);
Require(Run(series, 0, 0).SequenceEqual(signal), "Lower bounds");
Require(Run(series, 11, 12).SequenceEqual(Run(series, 10, 10)), "Upper bounds");
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var day = data.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    foreach (int a in Enumerable.Range(1, 10))
    foreach (int b in Enumerable.Range(1, 10)) Verify(day, a, b);
}
Console.WriteLine($"VininCyberCycle: {checks} checks passed.");
