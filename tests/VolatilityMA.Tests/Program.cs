using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    checks++;
}
var block = new VolatilityMA();
Check((block.Lookback, block.InitialPeriod, block.Barrier) == (100, 1, 2.0), "defaults");
Check(block.Execute([]).Count == 0, "empty input");
Check(block.Execute([14]).SequenceEqual([14d]), "one price");
Check(block.Execute([10, 10, 20]).Last() == 40d / 3, "equal to threshold");
Check(block.Execute([10, 10, 10, 20]).Last() == 20, "above threshold");
Check(block.Execute([10, 10, 10, 5]).Last() == 5, "downward reset");
Check(block.Execute([20, 10, 5, 2.5]).SequenceEqual([20d, 10, 5, 2.5]), "constant nonzero changes");
var edge = new VolatilityMA { Lookback = 100, Barrier = 2.5 };
foreach (double factor in new[] { 2.0, 2.0 - 1e-12, 2.0 + 1e-12 })
{
    // Twenty changes of 1/2 and eighty of zero give a deviation of 1/5.
    // The last change is on the boundary when the price doubles exactly.
    double[] xs = Enumerable.Range(0, 101).Select(i => Math.ScaleB(1, Math.Min(i, 19))).ToArray();
    xs[100] = xs[99] * factor;
    double result = edge.Execute(xs)[100];
    Check((result == xs[100]) == (factor > 2), $"strict full-window boundary {factor:R}, {result:R}");
}

var zeros = block.Execute([1, 0, 0, 5, 5]);
Check(Math.Abs(zeros[2] - 1d / 3) < 1e-14 && zeros[3] == 5 && zeros[4] == 5, "zero input");
Check(block.Execute([1, 5, 5, double.NaN, 15, 20, double.PositiveInfinity, 42])
    .SequenceEqual([1d, 5, 5, double.NaN, 15, 20, double.NaN, 42]), "missing data");
Check(block.Execute(Enumerable.Repeat(50d, 5000).ToArray()).All(v => v == 50), "no movement");
block.InitialPeriod = 3;
Check(block.Execute([10, 10, 10, 22, 22]).SequenceEqual([10d, 10, 10, 14, 16]), "three prices after reset");
Check(block.Execute([10, 12]).Last() == 11, "short initial window");
Check(block.Execute([double.MaxValue, -double.MaxValue]).Last() == 0, "extreme prices");

// Independently recompute the mean from the reset index and compare squared
// quantities in decimal, without a square root or division by deviation.
static double[] Reference(double[] prices, int window, int initial, decimal threshold)
{
    var y = new double[prices.Length];
    int first = 0, from = 0;
    for (int i = 0; i < prices.Length; i++)
    {
        if (!double.IsFinite(prices[i]))
        {
            y[i] = double.NaN;
            first = from = i + 1;
            continue;
        }
        if (i > first && prices[i] != 0)
        {
            decimal sum = 0, squares = 0, last = 0;
            int m = 0;
            for (int j = i; j > first && j > i - window; j--)
            {
                if (prices[j] == 0) continue;
                decimal change = 1 - (decimal)prices[j - 1] / (decimal)prices[j];
                if (j == i) last = change;
                sum += change;
                squares += change * change;
                ++m;
            }
            if (last != 0 && last * last * m * m > threshold * threshold * (m * squares - sum * sum))
                from = Math.Max(first, i - initial + 1);
        }
        decimal total = 0;
        for (int j = from; j <= i; j++) total += (decimal)prices[j];
        y[i] = (double)(total / (i + 1 - from));
    }
    return y;
}
var rng = new Random(114);
double[] prices = Enumerable.Range(0, 508).Select(i =>
    i == 228 ? double.NaN : i == 243 ? 0 : i < 10 || i > 340 && i < 368 ? 123.45 :
    Math.Round(48500 + rng.NextDouble() * 40 + Math.Sin(i * 0.21) * 55, 2)).ToArray();
double max = 0;
foreach (int window in new[] { 10, 15, 50, 100, 150, 200 })
foreach (int initial in new[] { 1, 2, 4, 10, 15 })
foreach (decimal threshold in new[] { 1m, 1.5m, 2m, 2.5m, 3m })
{
    block.Lookback = window;
    block.InitialPeriod = initial;
    block.Barrier = (double)threshold;
    var x = prices.ToArray();
    var y = block.Execute(x);
    Check(y.Count == x.Length && x.SequenceEqual(prices), "input and length");
    var expected = Reference(prices, window, initial, threshold);
    for (int i = 0; i < y.Count; i++)
    {
        double err = y[i].Equals(expected[i]) ? 0 : Math.Abs(y[i] - expected[i]);
        Check(err <= 1e-8, $"window={window}, initial={initial}, threshold={threshold}, i={i}, {y[i]} vs {expected[i]}");
        max = Math.Max(max, err);
    }
    foreach (int length in new[] { 0, 1, 2, window, window + 1, 228, 230, 244, 400 })
        Check(y.Take(length).SequenceEqual(block.Execute(prices[..length])), "unchanged prefix");
}
Console.WriteLine($"VolatilityMA: {checks} checks passed, max error {max:R}.");
