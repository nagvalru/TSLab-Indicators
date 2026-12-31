using TSLabIndicators;

var block = new Normalizer01();
if (block.NormalizationPeriod != 10)
    throw new Exception("Unexpected default period.");
Expect<ArgumentNullException>(() => block.Execute(null!));
foreach (int n in new[] { int.MinValue, 0, 31, int.MaxValue })
{
    block.NormalizationPeriod = n;
    Expect<ArgumentOutOfRangeException>(() => block.Execute([]));
}

Check(10, [], []);
Check(10, [100, 120, 105], [0.5, 1.0, 0.25]);
Check(3, [0, 1, 0.25, 0.25, 0.25, 0], [0.5, 1.0, 0.25, 0, 0.5, 0]);
Check(3, [Math.BitDecrement(1), Math.BitIncrement(1), 1], [0.5, 1.0, 1.0 / 3]);
double m = double.MaxValue;
Check(5, [-m, m, 0, m / 2, -m / 2], [0.5, 1.0, 0.5, 0.75, 0.25]);
Check(5, [m, -m, 0, m / 2, -m / 2], [0.5, 0, 0.5, 0.75, 0.25]);
Check(3, [-double.Epsilon, double.Epsilon, 0], [0.5, 1.0, 0.5]);
Check(3, [0, Math.BitIncrement(0), Math.BitDecrement(0)], [0.5, 1.0, 0]);

var rng = new Random(348);
var sample = Enumerable.Range(0, 1000).Select(_ => rng.Next(-5000, 5001) / 8.0).ToArray();
for (int n = 1; n <= 30; n++)
{
    Check(n, [42], [0.5]);
    Check(n, new double[45], Enumerable.Repeat(0.5, 45).ToArray());
    foreach (var missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        double[] input = [2, missing, .. Enumerable.Repeat(2.0, n), 3];
        Check(n, input, [0.5, .. Enumerable.Repeat(double.NaN, n), 0.5, n == 1 ? 0.5 : 1.0]);
    }
    var expected = new double[sample.Length];
    for (int i = 0; i < sample.Length; ++i)
    {
        var sorted = sample.Take(i + 1).TakeLast(n).Order().Select(x => (decimal)x).ToArray();
        decimal lo = sorted.First(), hi = sorted.Last();
        expected[i] = lo == hi ? 0.5 : (double)(((decimal)sample[i] - lo) / (hi - lo));
    }
    Check(n, sample, expected);
    Check(n, sample[..100], expected[..100]);
}
var values = new double[] { 1, 2, 3 };
Check(2, values, [0.5, 1.0, 1.0]);
values[1] = 4;
Check(2, values, [0.5, 1.0, 0]);
Console.WriteLine("Normalizer01 passed all periods, gaps, boundaries, extremes and prefix tests.");

void Check(int period, double[] x, double[] expected)
{
    var before = x.ToArray();
    block.NormalizationPeriod = period;
    var actual = block.Execute(x);
    var percent = new Normalizer { NormalizationPeriod = period }.Execute(x);
    if (!before.SequenceEqual(x) || actual.Count != expected.Length)
        throw new Exception("Input changed or wrong output length.");
    for (int i = 0; i < expected.Length; ++i)
    {
        double y = actual[i];
        if (!percent[i].Equals(y * 100)) throw new Exception($"Scale mismatch at {i}.");
        if (double.IsNaN(expected[i]) ? !double.IsNaN(y)
            : !double.IsFinite(y) || y is < 0 or > 1.0 || Math.Abs(y - expected[i]) > 1e-14)
            throw new Exception($"Period {period}, bar {i}: expected {expected[i]:R}, got {y:R}.");
    }
}

static void Expect<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new Exception($"Expected {typeof(T).Name}.");
}
