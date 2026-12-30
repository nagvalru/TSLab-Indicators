using TSLabIndicators;

int checkedBars = 0;
var block = new SeriesDoubleStochastic();
if ((block.StochPeriod, block.EmaSmoothPeriod) != (55, 15))
    throw new Exception("Defaults");

// Independent reference: absolute EMA values and fresh min/max scans on each bar.
static double[] Expected(double[] bars, int p, int n)
{
    int start = 0;
    var output = new double[bars.Length];
    var average = new decimal[bars.Length];
    decimal result = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        if (!double.IsFinite(bars[i]))
        {
            output[i] = double.NaN;
            start = i + 1;
            continue;
        }
        int left = Math.Max(start, i - p + 1);
        var candles = bars[left..(i + 1)];
        decimal low = (decimal)candles.Min();
        decimal high = (decimal)candles.Max();
        decimal k = low == high ? 50 : ((decimal)bars[i] - low) * 100 / (high - low);
        average[i] = i == start ? k : ((n - 1) * average[i - 1] + 2 * k) / (n + 1);
        var levels = average[left..(i + 1)];
        decimal bottom = levels.Min(), top = levels.Max();
        decimal score = top == bottom ? 50 : (average[i] - bottom) * 100 / (top - bottom);
        result = i == start ? score : ((n - 1) * result + 2 * score) / (n + 1);
        output[i] = (double)result;
    }
    return output;
}

IList<double> Check(double[] bars, int p = 55, int n = 15)
{
    var handler = new SeriesDoubleStochastic { StochPeriod = p, EmaSmoothPeriod = n };
    var actual = handler.Execute(bars);
    var wanted = Expected(bars, p, n);
    if (actual.Count != wanted.Length) throw new Exception("Length");
    for (int j = 0; j < wanted.Length; j++)
    {
        if (double.IsNaN(wanted[j]) ? !double.IsNaN(actual[j]) :
            !(actual[j] >= 0 && actual[j] <= 100 && Math.Abs(actual[j] - wanted[j]) < 1e-8))
            throw new Exception($"Bar {j} at ({p},{n}): {actual[j]} vs {wanted[j]}");
        checkedBars++;
    }
    return actual;
}

Check([]);
if (Check([15])[0] != 50) throw new Exception("Single value");
var flat = Enumerable.Repeat(8.0, 130).ToArray();
if (Check(flat).Any(x => x != 50)) throw new Exception("Neutral");
if (Check([..flat, 9])[^1] != 56.25 || Check([..flat, 7])[^1] != 43.75)
    throw new Exception("First break");
Check([1, 2, 10, 4, double.NaN, 0, 0, 2, double.PositiveInfinity, 4, double.NegativeInfinity, -3, -5]);
Check([0, 1, 2, 2, 2, 2, 2, 1, 0, -4, 3], 3, 5);
var random = new Random(243);
var history = Enumerable.Range(0, 237).Select(_ => random.Next(-200, 201) / 4.0).ToArray();
var full = Check(history);
for (int n = 1; n <= 85; n++)
    if (!Check(history[..n]).SequenceEqual(full.Take(n))) throw new Exception("Prefix");
for (int p = 1; p <= 80; p++)
for (int n = 5; n <= 25; n++)
    Check(history, p, n);
if (Check(history, 1).Any(x => x != 50)) throw new Exception("One-bar range");
if (!Check(history.Select(x => 2 * x - 60).ToArray()).SequenceEqual(full))
    throw new Exception("Positive affine transformation");
foreach (var (p, n) in new[] { (0, 15), (81, 15), (55, 4), (55, 26) })
{
    try { new SeriesDoubleStochastic { StochPeriod = p, EmaSmoothPeriod = n }.Execute(history); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}

// A one-ULP difference can span the entire range of the first two samples.
foreach (var (next, expected) in new[] { (1.0, 50.0), (Math.BitIncrement(1.0), 56.25),
                                         (Math.BitDecrement(1.0), 43.75) })
    if (block.Execute([1, next])[1] != expected) throw new Exception("Adjacent values");
foreach (double scale in new[] { double.Epsilon, 1, double.MaxValue })
{
    var values = block.Execute([-scale, scale, 0]);
    if (values[0] != 50 || values[1] != 56.25 || values[2] != 60.15625)
        throw new Exception("Input scale");
}
var moving = Enumerable.Range(0, 12000).Select(x => (double)x).ToArray();
block.StochPeriod = 2;
var rising = block.Execute(moving);
if (rising.Skip(500).Any(x => !(Math.Abs(x - 100) < 1e-10))) throw new Exception("Saturation");
if (!new SeriesDoubleStochastic().Execute(history).SequenceEqual(full)) throw new Exception("State");
Console.WriteLine($"Series Double Stochastic passed {checkedBars} decimal reference bars, 1680 parameter pairs and boundary tests.");
