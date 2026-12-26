using TSLabIndicators;

int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
void Near(double actual, double expected, double tolerance = 1e-11) =>
    Check(actual.Equals(expected) || Math.Abs(actual - expected) <= tolerance * Math.Max(1, Math.Abs(expected)),
        $"{actual:R} vs {expected:R}");

// Independent forward calculation: least squares around the mean bar index,
// with the original reciprocal weights when x is strictly less than one.
double[] Reference(double[] prices, int n, double x)
{
    double[] Fit(double[] input)
    {
        var result = new double[input.Length];
        for (int i = n; i < input.Length; i++)
        {
            double top = 0, bottom = 0;
            for (int j = 0; j < n; j++)
            {
                double position = j - (n - 1) / 2.0;
                top += position * input[i - n + 1 + j];
                bottom += position * position;
            }
            result[i] = top / bottom;
        }
        return result;
    }

    var rate = new double[prices.Length];
    for (int i = n + 2; i < prices.Length; i++)
    {
        double Change(int k)
        {
            double basis = prices[i - k];
            return basis == 0 || !double.IsFinite(basis) || !double.IsFinite(prices[i]) ?
                double.NaN : (prices[i] / basis - 1) * 100 / k;
        }
        if (x == 1) rate[i] = Change(n + 1);
        else
        {
            double numerator = 0, denominator = 0;
            foreach (int j in new[] { -1, 0, 1, 2 })
            {
                double weight = 1 / (j == 0 ? x + 0.0001 : Math.Abs(x - j));
                numerator += Change(n + j) * weight;
                denominator += weight;
            }
            rate[i] = numerator / denominator;
        }
    }
    return Fit(Fit(rate));
}
var block = new MomentumDoubleSlope();
Check(block.Nio == 14 && block.Xio == 0.5, "defaults");
Check(block.Execute([]).Count == 0, "empty");
Check(block.Execute(Enumerable.Repeat(50d, 16).ToArray()).All(y => y == 0), "warmup");
block.Nio = 3;
block.Xio = 1;
double[] linear = Enumerable.Range(10, 20).Select(i => (double)i).ToArray();
var endpoint = block.Execute(linear);
Check(endpoint.Take(5).All(y => y == 0), "n+2 zeros");
Near(endpoint[5], 25d / 11);
Check(block.Execute(Enumerable.Repeat(42d, 60).ToArray()).All(y => y == 0), "endpoint on constant prices");
block.Xio = 1 - 1e-10;
for (int i = 0; i < linear.Length; i++) Near(block.Execute(linear)[i], endpoint[i], 1e-9);
foreach (var value in new[] { 0d, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] missing = Enumerable.Range(1, 55).Select(i => (double)i).ToArray();
    missing[5] = value;
    foreach (var x in new[] { 0.5, 1.0 })
    {
        block.Xio = x;
        var actual = block.Execute(missing);
        var expected = Reference(missing, 3, x);
        for (int j = 0; j < missing.Length; j++) Near(actual[j], expected[j]);
        if (x == 0.5)
            Check(double.IsNaN(actual[14]) && double.IsFinite(actual[15]), "recovery");
        else if (value == 0)
            Check(double.IsFinite(actual[7]) && double.IsNaN(actual[9]), "ignore unused bases");
    }
}
var random = new Random(81);
double[] prices = Enumerable.Range(0, 3160).Select(i => 80 + Math.Sin(i * 0.031) * 9 + random.NextDouble()).ToArray();
var original = prices.ToArray();
foreach (var n in new[] { 3, 4, 5, 14, 33, 50, 100, 200, 999, 1000 })
{
    block.Nio = n;
    var source = prices[..Math.Max(400, 3 * n + 20)];
    foreach (var x in new[] { 0.01, 0.1, 0.25, 0.5, 0.7, 0.99, 1 })
    {
        block.Xio = x;
        var actual = block.Execute(source);
        var expected = Reference(source, n, x);
        Check(actual.Count == source.Length, "length");
        for (int j = 0; j < source.Length; j++) Near(actual[j], expected[j]);
        Check(actual.Take(n + 2).All(y => y == 0), "startup");
        foreach (var m in new[] { 0, 1, n - 1, n, n + 2, n + 3, 3 * n, source.Length - 1 })
            Check(block.Execute(source[..m]).SequenceEqual(actual.Take(m)), "history changed");
        Check(block.Execute(source.Select(y => 8 * y).ToArray()).SequenceEqual(actual), "price scale");
    }
}
block.Nio = 14;
for (int j = 1; j <= 100; j++)
{
    block.Xio = j / 100.0;
    var expected = Reference(prices[..140], 14, block.Xio);
    var actual = block.Execute(prices[..140]);
    for (int i = 0; i < actual.Count; i++) Near(actual[i], expected[i]);
}
Check(prices.SequenceEqual(original), "input unchanged");
Console.WriteLine($"MomentumDoubleSlope: {checks} checks passed.");
