using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    checks++;
}
void Near(double actual, double expected)
{
    Check(actual.Equals(expected) || Math.Abs(actual - expected) <= 1e-10 * Math.Max(1, Math.Abs(expected)),
        $"{actual:R} vs {expected:R}");
}

// The mean of every pairwise slope weighted by the squared time distance
// equals the least-squares slope. This uses all pairs rather than mirrored ones.
double Reference(double[] x, int end, int n)
{
    if (end < n || n == 1) return 0;
    double numerator = 0, denominator = 0;
    for (int left = end - n + 1; left < end; left++)
    for (int right = left + 1; right <= end; right++)
    {
        int distance = right - left;
        numerator += distance * (x[right] - x[left]);
        denominator += distance * distance;
    }
    return 100 * numerator / denominator;
}

var block = new LinearRegressionSlope();
Check(block.Length == 14, "default");
Check(block.Execute([]).Count == 0, "empty");
Check(block.Execute([1, 2, 3]).All(v => v == 0), "short");
block.Length = 3;
Check(block.Execute([1, 2, 3, 4, 5]).SequenceEqual([0d, 0, 0, 100, 100]), "first fit");
Check(block.Execute([10, 10, 10, 10, 11, 11, 11, 11]).SequenceEqual([0d, 0, 0, 0, 50, 50, 0, 0]), "step");
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var y = block.Execute([1, 2, 3, gap, 5, 6, 7, 8]);
    Check(y.Skip(3).Take(3).All(double.IsNaN), "gap includes midpoint");
    Near(y[6], 100);
    Near(y[7], 100);
}
var rng = new Random(80);
double[] prices = Enumerable.Range(0, 210).Select(i => 48000 + 200 * Math.Sin(i * 0.1) + rng.NextDouble()).ToArray();
double[] original = prices.ToArray();
double[] large = Enumerable.Range(0, 130).Select(i => 1e12 + i * 0.01).ToArray();
foreach (int n in Enumerable.Range(1, 100))
{
    block.Length = n;
    foreach (var source in new[] { prices, large })
    {
        var y = block.Execute(source);
        Check(y.Count == source.Length, "length");
        for (int i = 0; i < y.Count; i++) Near(y[i], Reference(source, i, n));
        foreach (int count in new[] { 0, 1, n - 1, n, n + 1, 119, source.Length - 1 })
            Check(block.Execute(source[..count]).SequenceEqual(y.Take(count)), "closed bars");
    }
    foreach (double step in new[] { -0.25, 0, 0.5 })
    {
        var x = Enumerable.Range(0, 160).Select(i => 1e12 + i * step).ToArray();
        var y = block.Execute(x);
        for (int i = 0; i < x.Length; i++) Near(y[i], n == 1 || i < n ? 0 : 100 * step);
    }
    var shifted = prices.Select(v => v + 1024).ToArray();
    Check(block.Execute(shifted).SequenceEqual(block.Execute(prices)), "translation");
}
Check(prices.SequenceEqual(original), "input unchanged");
block.Length = 1;
Check(block.Execute(prices).All(v => v == 0), "period one");
block.Length = 14;
var repeat = block.Execute(prices);
block.Length = 50;
block.Execute(large);
block.Length = 14;
Check(block.Execute(prices).SequenceEqual(repeat), "runs are independent");
Console.WriteLine($"LinearRegressionSlope: {checks} checks passed.");
