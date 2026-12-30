using TSLabIndicators;

int checkedBars = 0;
var block = new SeriesSlowStochastic();
if ((block.Kperiod, block.D) != (14, false)) throw new Exception("Defaults");

// Recompute each range and both arithmetic means from slices in decimal.
static double[] Expected(double[] values, int period, bool signal)
{
    var rank = new List<decimal>();
    var main = new List<decimal>();
    var output = new double[values.Length];
    int first = 0;
    for (int i = 0; i < values.Length; i++)
    {
        if (!double.IsFinite(values[i]))
        {
            rank.Clear();
            main.Clear();
            output[i] = double.NaN;
            first = i + 1;
            continue;
        }
        var range = values[Math.Max(first, i - period + 1)..(i + 1)];
        decimal low = (decimal)range.Min(), high = (decimal)range.Max();
        rank.Add(high == low ? 50 : 100 * ((decimal)values[i] - low) / (high - low));
        main.Add(rank.TakeLast(3).Average());
        output[i] = (double)(signal ? main.TakeLast(3).Average() : main.Last());
    }
    return output;
}

IList<double> Check(double[] values, int period, bool signal)
{
    var handler = new SeriesSlowStochastic { Kperiod = period, D = signal };
    var copy = values.ToArray();
    var actual = handler.Execute(values);
    var expected = Expected(copy, period, signal);
    if (!values.SequenceEqual(copy) || actual.Count != values.Length) throw new Exception("Input");
    for (int j = 0; j < expected.Length; j++)
    {
        if (double.IsNaN(expected[j]) ? !double.IsNaN(actual[j]) :
            !(actual[j] >= 0 && actual[j] <= 100 && Math.Abs(actual[j] - expected[j]) < 1e-10))
            throw new Exception($"Bar {j} at ({period},{signal}): {actual[j]} vs {expected[j]}");
        checkedBars++;
    }
    return actual;
}

var random = new Random(245);
var data = Enumerable.Range(0, 1440).Select(_ => random.Next(-4000, 4000) / 10.0).ToArray();
double[] sample = [0, 10, 5, 0];
if (!Check(sample, 14, false).SequenceEqual(new double[] { 50, 75, 200.0 / 3, 50 }))
    throw new Exception("Warm-up");
foreach (bool signal in new[] { false, true })
{
    block.D = signal;
    Check([], 14, signal);
    Check([2], 14, signal);
    Check([0, 1, 0, 2, 1, 1, 1, 1, 1, -3, 0], 3, signal);
    Check([7, -2, 5, double.NaN, 5, 6, 8, double.NegativeInfinity, 4,
        double.PositiveInfinity, 4, 4, -1, 6, 4], 14, signal);
    var flat = Enumerable.Repeat(50d, 100).ToArray();
    if (Check(flat, 14, signal).Any(x => x != 50)) throw new Exception("Constant input");
    Check([..flat, 55, ..flat], 14, signal);
    var full = Check(data, 14, signal);
    if (Check(data, 1, signal).Any(x => x != 50)) throw new Exception("One-bar range");
    for (int j = 1; j <= 60; j++)
        if (!Check(data[..j], 14, signal).SequenceEqual(full.Take(j))) throw new Exception("Prefix");
    for (int n = 1; n <= 20; n++) Check(data, n, signal);
    foreach (double scale in new[] { double.Epsilon, 1, double.MaxValue })
    {
        var extreme = block.Execute(new double[] { -scale, scale, 0 });
        if (extreme[0] != 50 || extreme[1] != (signal ? 62.5 : 75)
            || Math.Abs(extreme[2] - (signal ? 575.0 / 9 : 200.0 / 3)) > 1e-12)
            throw new Exception("Price scale");
    }
    foreach (double other in new[] { Math.BitIncrement(1.0), 1.0, Math.BitDecrement(1.0) })
    {
        var pair = block.Execute(new[] { 1.0, other });
        if (pair[1] != 50 + Math.Sign(other - 1) * (signal ? 12.5 : 25))
            throw new Exception("Adjacent values");
    }
    if (!block.Execute(data).SequenceEqual(full)) throw new Exception("State");
}
foreach (int p in new[] { -1, 0, 21, int.MaxValue })
{
    try { new SeriesSlowStochastic { Kperiod = p }.Execute(data); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}
Console.WriteLine($"Slow Stochastic of a Series passed {checkedBars} decimal reference bars, 40 parameter pairs and boundary tests.");
