using TSLab.Script.Handlers;
using TSLabIndicators;

static IList<double> Run(double[] x, int period = 10) =>
    new DoubleSmoothedEMA { Period = period }.Execute(x);

static void Check(IList<double> actual, IList<double> expected, string label)
{
    if (actual.Count != expected.Count) throw new Exception(label + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (actual[i].Equals(expected[i])) continue;
        if (!double.IsFinite(actual[i]) || !double.IsFinite(expected[i]) ||
            Math.Abs(actual[i] - expected[i]) > 1e-11 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"{label} at {i}: {actual[i]:R} vs {expected[i]:R}");
    }
}

// For two identical stages the weight of an observation k bars ago is
// (k + 1) * a^2 * (1 - a)^k. The first price absorbs all earlier weights.
static double[] Reference(double[] x, int period)
{
    double a = 2.0 / (Math.Sqrt(period) + 1);
    var y = new double[x.Length];
    for (int i = 0; i < y.Length; i++)
    {
        y[i] = x[0];
        double weight = a * a;
        for (int k = 0; k < i; k++)
        {
            y[i] += (x[i-k] - x[0]) * (k + 1) * weight;
            weight *= 1 - a;
        }
    }
    return y;
}

if (new DoubleSmoothedEMA().Period != 10) throw new Exception("default");
Check(Run([]), [], "empty");
Check(Run([42]), [42], "one bar");
Check(Run([0, 9, 0], 4), [0, 4, 8.0/3], "impulse");
Check(Run([double.NaN, 0, 9, double.PositiveInfinity, double.NegativeInfinity, 9, 0], 4),
    [double.NaN, 0, 4, double.NaN, double.NaN, 9, 5], "reset both stages");
double[] extreme = [double.MaxValue, -double.MaxValue, 1, double.Epsilon];
if (!Run(extreme, 1).SequenceEqual(extreme) || !Run(extreme, 0).SequenceEqual(extreme))
    throw new Exception("identity");
if (Run(extreme, 2).Any(x => !double.IsFinite(x))) throw new Exception("overflow");

int[] t = Enumerable.Range(0, 207).ToArray();
double[][] inputs = [
    t.Select(_ => 15.0).ToArray(),
    t.Select(i => i - 95.0).ToArray(),
    t.Select(i => i < 50 ? 0.0 : 1.0).ToArray(),
    t.Select(i => 8 * Math.Sin(i * 0.12) - 0.03 * i).ToArray()
];
foreach (var x in inputs)
{
    Check(Run(x, 51), Run(x, 50), "maximum");
    for (int n = 1; n <= 50; n++)
    {
        var before = x.ToArray();
        var y = Run(x, n);
        Check(y, Reference(x, n), $"period {n}");
        if (!before.SequenceEqual(x)) throw new Exception("input mutated");
        int root = (int)Math.Sqrt(n);
        if (root * root == n && root > 1)
        {
            IList<double> Smooth(IList<double> data) => new EMA { Period = root }.Execute(data);
            Check(y, Smooth(Smooth(x)), "pair of native EMAs");
        }
        foreach (int bars in new[] {1, 2, n, n + 1, 100, 206})
            if (!Run(x[..bars], n).SequenceEqual(y.Take(bars))) throw new Exception("changed prefix");
    }
}
Console.WriteLine("Double-Smoothed EMA passed: periods 1..50, native pairs, prefixes, gaps and limits.");
