using TSLabIndicators;

static IList<double> Run(double[] data, int first = 9, int second = 30) =>
    new StDevAdaptiveEMA { StDevPeriod1 = first, StDevPeriod2 = second }.Execute(data);

static void Check(IList<double> actual, IList<double> expected, string label)
{
    if (actual.Count != expected.Count) throw new Exception(label + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (actual[i].Equals(expected[i])) continue;
        if (!double.IsFinite(actual[i]) || !double.IsFinite(expected[i]) ||
            Math.Abs(actual[i] - expected[i]) > 1e-10 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"{label} at {i}: {actual[i]:R} vs {expected[i]:R}");
    }
}

// Independent batch reference. Center each window on its first observation
// and calculate the sample variance in two passes.
static double[] Reference(double[] x, int p, int q)
{
    static double Sigma(double[] x, int end, int length)
    {
        int start = Math.Max(0, end + 1 - length);
        if (start == end) return 0;
        double sum = 0, m2 = 0;
        for (int j = start; j <= end; j++) sum += x[j] - x[start];
        double mean = sum / (end - start + 1);
        for (int j = start; j <= end; j++)
        {
            double diff = x[j] - x[start] - mean;
            m2 += diff * diff;
        }
        return Math.Sqrt(m2 / (end - start));
    }

    var y = x.ToArray();
    for (int i = q + 1; i < x.Length; ++i)
    {
        double denominator = Sigma(x, i, q);
        double weight = denominator == 0 ? 0 : 2 * Sigma(x, i, p) / ((p + 1) * denominator);
        y[i] = weight * x[i] + (1 - weight) * y[i - 1];
    }
    return y;
}

var block = new StDevAdaptiveEMA();
if (block.StDevPeriod1 != 9 || block.StDevPeriod2 != 30) throw new Exception("defaults");
Check(Run([]), [], "empty");
Check(Run([50]), [50], "one");
Check(Run([100, 103, 105, 107], 2, 2), [100, 103, 105, 105 + 4.0 / 3], "first weighted bar");
Check(Run([1, 2, 3, 4, 5], 5, 1), [1, 2, 2, 2, 2], "unit denominator period");
Check(Run([1, 2, 3, 4, 5], 1, 2), [1, 2, 3, 3, 3], "unit numerator period");
Check(Run([1, 2, 3, 3, 5], 4, 2), Reference([1, 2, 3, 3, 5], 4, 2), "zero denominator");
Check(Run([1, 2, 3, 6, 6, 7], 2, 3), [1, 2, 3, 6, 6, 6 + 2.0 / Math.Sqrt(6)], "zero numerator");
var flat = Enumerable.Repeat(50.0, 250).ToArray();
Check(Run(flat), flat, "flat");
var jump = flat.Append(51.0).ToArray();
Check(Run(jump), Reference(jump, 9, 30), "resume");
if (Run(jump, 2, 100)[250] <= 51) throw new Exception("weight above one");
var small = Enumerable.Range(0, 160).Select(i => 50.0 + i % 2).ToArray();
Check(Run(small), Reference(small, 9, 30), "low variance");
Check(Run(small.Select(v => v / 1000).ToArray()), Run(small).Select(y => y / 1000).ToArray(), "scale");
var spike = flat.ToArray();
spike[100] = 1000000;
Check(Run(spike), Reference(spike, 9, 30), "spike leaves window");
var prices = new[] { 10.0, 11, 12, 14, 15, 16, 21, 19, 20, 23 };
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    Check(Run([.. prices, gap, .. prices], 4, 2),
        Run(prices, 4, 2).Concat([double.NaN]).Concat(Run(prices, 4, 2)).ToArray(), "reset");

var rng = new Random(64);
double[] x = Enumerable.Range(0, 601).Select(i => 50000 + rng.Next(-250, 251) * 0.125).ToArray();
int points = 0;
foreach (int p in new[] { 1, 2, 3, 9, 30, 50, 60 })
foreach (int q in new[] { 1, 2, 5, 9, 30, 50, 100 })
{
    var output = Run(x, p, q);
    Check(output, Reference(x, p, q), "reference");
    points += output.Count;
    foreach (var n in new[] { 0, 1, 2, p, q, q + 1, q + 2, 305, 600 }.Distinct())
    {
        if (!output.Take(n).SequenceEqual(Run(x[..n], p, q))) throw new Exception("future bars");
        points += n;
    }
}
Check(Run(x, 0, 101), Run(x, 1, 100), "bounds");
Check(Run(x, 61, 0), Run(x, 60, 1), "reverse bounds");
Check(block.Execute(x), Reference(x, 9, 30), "reuse");
Check(block.Execute(small), Reference(small, 9, 30), "different input");
Console.WriteLine($"Standard Deviation Adaptive EMA OK. {points} reference and prefix values, 49 pairs plus edge cases.");
