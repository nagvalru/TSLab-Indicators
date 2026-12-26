using TSLabIndicators;

static IList<double> Run(double[] x, double alpha = 0.2, double beta = 0.3) =>
    new TrendAdjustedEMA { Alpha = alpha, Beta = beta }.Execute(x);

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

// Direct level and slope equations in decimal, independent of the
// incremental form in the block. The observation precedes the output.
static double[] Reference(double[] x, decimal alpha, decimal beta)
{
    var y = new double[x.Length];
    decimal level = (decimal)x[0], slope = 0;
    y[0] = x[0];
    for (int i = 1; i < y.Length; i++)
    {
        decimal previous = level;
        level = alpha * (decimal)x[i-1] + (1 - alpha) * (level + slope);
        slope = beta * (level - previous) + (1 - beta) * slope;
        y[i] = (double)level;
    }
    return y;
}

var block = new TrendAdjustedEMA();
if (block.Alpha != 0.2 || block.Beta != 0.3) throw new Exception("defaults");
Check(Run([]), [], "empty");
Check(Run([10]), [10], "one bar");
Check(Run([10, 20, 20, 100]), [10, 10, 12, 14.08], "manual");
Check(Run([10, double.NaN, 20, 30, 40]), [10, 10, double.NaN, 20, 22], "gap");
Check(Run([double.NaN, double.PositiveInfinity, 8, 1, 0]),
    [double.NaN, double.NaN, double.NaN, 8, 6.6], "initial gaps");
Check(Run([1, 8, double.NegativeInfinity, 6, 9]), [1, 1, 2.4, double.NaN, 6], "reset slope");
Check(Run([double.MaxValue, -double.MaxValue, 1, 2]),
    [double.MaxValue, double.MaxValue, double.NaN, 1], "overflow reset");
double[] flat = Enumerable.Repeat(50.0, 1000).ToArray();
// Using the first price as the initial slope would give 90 on bar 2.
if (block.Execute(flat)[1] != 50) throw new Exception("initial slope");
var t = Enumerable.Range(0, 230);
double[][] inputs = [
    t.Select(i => i - 95.0).ToArray(),
    t.Select(i => i < 50 ? 0.0 : 1.0).ToArray(),
    t.Select(i => i == 42 ? 10.0 : 0.0).ToArray(),
    t.Select(i => 8 * Math.Sin(i * 0.12) - 0.03 * i).ToArray()
];
Check(Run(inputs[0], 0, 1), Run(inputs[0], .1, .8), "limits");
Check(Run(inputs[0], double.NaN, double.PositiveInfinity), Run(inputs[0]), "fallback");
for (int p = 1; p <= 8; p++)
for (int q = 1; q <= 8; q++)
{
    block.Alpha = p / 10.0;
    block.Beta = q / 10.0;
    if (!block.Execute(flat).SequenceEqual(flat)) throw new Exception("constant");
    foreach (var x in inputs)
    {
        var before = x.ToArray();
        var y = block.Execute(x);
        Check(y, Reference(x, p/10m, q/10m), $"alpha {p} beta {q}");
        if (!before.SequenceEqual(x)) throw new Exception("input mutated");
        foreach (int bars in new[] {2, 3, 42, 43, 110, 229})
        {
            var part = x[..bars];
            if (!block.Execute(part).SequenceEqual(y.Take(bars))) throw new Exception("changed prefix");
            part[^1] = double.NaN;
            if (!block.Execute(part).SequenceEqual(y.Take(bars))) throw new Exception("uses current input");
        }
    }
}
Console.WriteLine("Trend-adjusted EMA passed: 64 parameter pairs, initial slope, gaps, boundaries and unchanged prefixes.");
