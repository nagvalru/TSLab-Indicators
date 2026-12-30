using TSLabIndicators;

int checkedBars = 0;
var block = new SeriesStochasticJMA();
if ((block.Kperiod, block.D, block.postSmooth) != (14, false, 0)) throw new Exception("Defaults");

// Recompute each range and the arithmetic mean from slices in decimal.
static double[] Expected(double[] values, int period, bool signal)
{
    var rank = new List<decimal>();
    var output = new double[values.Length];
    int first = 0;
    for (int i = 0; i < values.Length; i++)
    {
        if (!double.IsFinite(values[i]))
        {
            rank.Clear();
            output[i] = double.NaN;
            first = i + 1;
            continue;
        }
        var range = values[Math.Max(first, i - period + 1)..(i + 1)];
        decimal low = (decimal)range.Min(), high = (decimal)range.Max();
        rank.Add(high == low ? 50 : 100 * ((decimal)values[i] - low) / (high - low));
        output[i] = (double)(signal ? rank.TakeLast(3).Average() : rank.Last());
    }
    return output;
}

IList<double> Check(double[] values, int period, bool signal)
{
    var handler = new SeriesStochasticJMA { Kperiod = period, D = signal };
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

var random = new Random(247);
var data = Enumerable.Range(0, 1440).Select(_ => random.Next(-4000, 4000) / 10.0).ToArray();
double[] sample = [0, 10, 5, 0];
if (!Check(sample, 14, false).SequenceEqual(new double[] { 50, 100, 50, 0 }))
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
        if (extreme[0] != 50 || extreme[1] != (signal ? 75 : 100)
            || Math.Abs(extreme[2] - (signal ? 200.0 / 3 : 50)) > 1e-12)
            throw new Exception("Price scale");
    }
    foreach (double other in new[] { Math.BitIncrement(1.0), 1.0, Math.BitDecrement(1.0) })
    {
        var pair = block.Execute(new[] { 1.0, other });
        if (pair[1] != 50 + Math.Sign(other - 1) * (signal ? 25 : 50))
            throw new Exception("Adjacent values");
    }
    if (!block.Execute(data).SequenceEqual(full)) throw new Exception("State");
}
foreach (int p in new[] { -1, 0, 21, int.MaxValue })
{
    try { new SeriesStochasticJMA { Kperiod = p }.Execute(data); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}

// A tied high and a new high both place the current observation at 100.
if (!Check([3, 4, 3, 4, 5], 4, false).SequenceEqual(new double[] { 50, 100, 0, 100, 100 }))
    throw new Exception("Tied extreme");
int smoothChecks = 0;
foreach (bool signal in new[] { false, true })
{
    var raw = new SeriesStochasticJMA { D = signal }.Execute(data);
    if (signal && !raw.SequenceEqual(new SeriesSlowStochastic().Execute(data)))
        throw new Exception("Fast D should agree with slow K");
    foreach (int length in Enumerable.Range(1, 20))
    {
        var smooth = new SeriesStochasticJMA { D = signal, postSmooth = length };
        var actual = smooth.Execute(data);
        var expected = new JMA { Length = length, Phase = 0 }.Execute(raw);
        for (int j = 0; j < data.Length; j++)
        {
            if (!double.IsFinite(actual[j]) || actual[j] != expected[j] ||
                (j < length + 60 && actual[j] != raw[j]))
                throw new Exception($"Smoothed {length} at {j}");
            smoothChecks++;
        }
        foreach (int n in new[] { 0, 1, 2, length - 1, length, length + 60, length + 61, 190, 1307 })
            if (!actual.Take(n).SequenceEqual(smooth.Execute(data[..n])))
                throw new Exception("Smoothed prefix");
        var broken = data.ToArray();
        broken[500] = double.NaN;
        var revised = smooth.Execute(broken);
        if (!double.IsNaN(revised[500]) || !revised.Take(500).SequenceEqual(actual.Take(500)) ||
            !revised.Skip(501).SequenceEqual(smooth.Execute(data[501..])))
            throw new Exception("Reset after missing reading");
        if (smooth.Execute(Enumerable.Repeat(4d, 120).ToArray()).Any(x => x != 50))
            throw new Exception("Flat smoothed series");
        // The first real movement must not revise the preceding flat readings.
        var trend = smooth.Execute([..Enumerable.Repeat(4d, 120), 5, 6, 6, 6]);
        if (trend.Take(120).Any(x => x != 50) || !trend.Skip(120).Any(x => x > 50))
            throw new Exception("Flat prefix followed by a rise");
    }
}
foreach (int p in new[] { -1, 21, int.MaxValue })
{
    try { new SeriesStochasticJMA { postSmooth = p }.Execute(data); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid smoothing period");
}
Console.WriteLine($"Series stochastic passed {checkedBars} decimal checks and {smoothChecks} smoothing checks.");
