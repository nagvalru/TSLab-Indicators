using System.Text.Json;
using TSLabIndicators;

int checks = 0;
var block = new StDevRatio();
if (block.ShortStDevPeriod != 5 || block.LongStDevPeriod != 50)
    throw new Exception("defaults");

IList<double> Run(double[] input, int n = 5, int m = 50)
{
    block.ShortStDevPeriod = n;
    block.LongStDevPeriod = m;
    var output = block.Execute(input);
    if (output.Count != input.Length) throw new Exception("length");
    return output;
}

void Check(double value, double expected, string id)
{
    if (!value.Equals(expected) &&
        (expected is 0 or 1 || !double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > 2e-12 * Math.Abs(expected)))
        throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    ++checks;
}

// Independent two-pass decimal reference on prices quoted in decimal units.
void Verify(double[] input)
{
    var deviations = new double[101][];
    for (int n = 1; n <= 100; ++n)
    {
        var sd = deviations[n] = new double[input.Length];
        for (int i = 1; i < input.Length && n > 1; ++i)
        {
            int k = Math.Min(i + 1, n);
            decimal sum = 0, squares = 0;
            for (int j = i + 1 - k; j <= i; ++j) sum += (decimal)input[j];
            decimal mean = sum / k;
            for (int j = i + 1 - k; j <= i; ++j)
            {
                decimal diff = (decimal)input[j] - mean;
                squares += diff * diff;
            }
            sd[i] = Math.Sqrt((double)(squares / (k - 1)));
        }
    }
    for (int n = 1; n <= 30; ++n)
    for (int m = 10; m <= 100; ++m)
    {
        var output = Run(input, n, m);
        for (int i = 0; i < input.Length; ++i)
        {
            double denominator = deviations[m][i];
            Check(output[i], denominator == 0 ? double.NaN : deviations[n][i] / denominator, "grid");
        }
    }
}

Run([]);
Check(Run([10])[0], double.NaN, "one");
Check(Run([10, 11])[1], 1, "same partial windows");
Check(Run([10, 11], 1, 100)[1], 0, "zero numerator");
foreach (double price in new[] { 50.3, 50102.1, 0, -0.02 })
    foreach (double value in Run(Enumerable.Repeat(price, 210).ToArray()))
        Check(value, double.NaN, "no variation");
var impulse = Enumerable.Range(0, 170).Select(i => i == 64 ? 100d : 50d).ToArray();
var reverse = Run(impulse, 30, 10);
for (int i = 74; i < 94; ++i) Check(reverse[i], double.NaN, "zero denominator");
Check(Run(impulse)[74], 0, "flat short window");
Check(Run(impulse)[114], double.NaN, "impulse left both windows");
Check(Run(impulse)[64], Math.Sqrt(10), "sample variances");
foreach (var (origin, scale) in new[] { (50, 1), (500000, 10), (10000, 100) })
{
    double[] pattern = [3, 3, 3, 3, 3, 0, 0, 0, 2, 3];
    var series = Enumerable.Range(0, 170).Select(i => (origin + pattern[i % 10]) / scale).ToArray();
    var ratio = Run(series, 5, 10);
    for (int i = 9; i < series.Length; i += 10) Check(ratio[i], 1, "no false crossing");
}
double[] alternating = Enumerable.Range(0, 150).Select(i => (501021 + i % 2) / 10d).ToArray();
Verify(alternating);
foreach (var (x, y) in new[] { (double.Epsilon, 0d), (1e-250, -1e-250),
    (double.MaxValue, -double.MaxValue), (50102.1, Math.BitIncrement(50102.1)), (1e18, Math.BitIncrement(1e18)) })
{
    var alternatingPair = Enumerable.Range(0, 100).Select(i => i % 2 == 0 ? x : y).ToArray();
    Check(Run(alternatingPair, 2, 100)[99], Math.Sqrt(1.98), "range");
}
double[] data = Enumerable.Range(0, 234).Select(i => 50100d + (i * i * 7 % 791) / 100d).ToArray();
var copy = data.ToArray();
Verify(data);
var baseline = Run(data);
for (int k = 1; k < data.Length; ++k)
    if (!Run(data[..k]).SequenceEqual(baseline.Take(k))) throw new Exception("closed bar changed");
foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var split = Run([.. data, missing, .. data]);
    Check(split[data.Length], double.NaN, "gap");
    if (!split.Take(data.Length).SequenceEqual(baseline) ||
        !split.Skip(data.Length + 1).SequenceEqual(baseline)) throw new Exception("reset");
}
if (!data.SequenceEqual(copy)) throw new Exception("mutation");
if (!Run(data, 0, 101).SequenceEqual(Run(data, 1, 100)) ||
    !Run(data, 31, 1).SequenceEqual(Run(data, 30, 10))) throw new Exception("limits");
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(json.RootElement.GetProperty("BarC").EnumerateArray().Select(b => b.GetDouble()).ToArray());
}
Console.WriteLine($"StDevRatio: {checks} checks passed.");
