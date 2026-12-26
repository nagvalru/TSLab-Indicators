using TSLabIndicators;

int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
void Equal(double actual, double expected)
{
    Check(actual.Equals(expected) || (double.IsFinite(actual) && double.IsFinite(expected)
        && Math.Abs(actual - expected) <= 1e-12 * Math.Abs(expected)), $"{actual:R} vs {expected:R}");
}
void Series(IList<double> actual, params double[] expected)
{
    Check(actual.Count == expected.Length, "length");
    for (int i = 0; i < expected.Length; i++) Equal(actual[i], expected[i]);
}
var block = new SmaDeviation();
Check(block.MaPeriod == 20, "default");
Series(block.Execute(Array.Empty<double>()));
Series(block.Execute(new[] { 12.0 }), 0);
Series(block.Execute(new[] { 2.0, 4, 9 }), 0, 1, 4);
block.MaPeriod = 3;
double[] first = [1, 2, 3, 4, 5];
double[] second = [100, 100, 100, 100, 100];
Series(block.Execute(first), 0, 0.5, 1, 1, 1);
Series(block.Execute(second), 0, 0, 0, 0, 0);
Series(block.Execute(first), 0, 0.5, 1, 1, 1);
Series(block.Execute(new double[] { 2, 2, 8, 8, 8 }), 0, 0, 4, 2, 0);
Series(block.Execute(new double[] { 0, -6, -6, 0 }), 0, -3, -2, 4);
double nan = double.NaN;
foreach (double gap in new[] { nan, double.PositiveInfinity, double.NegativeInfinity })
{
    Series(block.Execute(new[] { 1, 2, gap, 4, 5, 6, 7 }), 0, 0.5, nan, nan, nan, 1, 1);
    Series(block.Execute(new[] { gap, gap, 1, 1, 1 }), nan, nan, nan, nan, 0);
}
block.MaPeriod = 1;
Series(block.Execute(new[] { 0, nan, 12, 5 }), 0, nan, 0, 0);
block.MaPeriod = 2;
Series(block.Execute(new[] { -double.MaxValue, double.MaxValue, 0 }), 0, double.MaxValue, -double.MaxValue / 2);
block.MaPeriod = 3;
Series(block.Execute(new[] { -double.MaxValue, -double.MaxValue, double.MaxValue }), 0, 0, nan);
Series(block.Execute(new[] { 1e15, 1e15, 1e15 + 1 }), 0, 0, 2.0 / 3);
var rng = new Random(83);
double[] prices = Enumerable.Range(0, 1501).Select(i => 48000 + rng.Next(-3000, 3001) / 8.0).ToArray();
double[] original = prices.ToArray();
foreach (int n in Enumerable.Range(1, 50))
{
    block.MaPeriod = n;
    var output = block.Execute(prices);
    Check(output.Count == prices.Length, "count");
    var other = block.Execute(Enumerable.Repeat(0.1, prices.Length).ToArray());
    for (int i = 0; i < prices.Length; i++)
    {
        int count = Math.Min(i + 1, n);
        decimal sum = 0;
        for (int j = 0; j < count; j++) sum += (decimal)prices[i - j];
        Equal(output[i], (double)(((decimal)prices[i] * count - sum) / count));
        Equal(other[i], 0);
    }
    for (int length = 0; length < 81; length++)
        Check(output.Take(length).SequenceEqual(block.Execute(prices[..length])), "prefix");
    var corrected = prices[..];
    corrected[65] += 9;
    var update = block.Execute(corrected);
    for (int i = 0; i < prices.Length; i++)
    {
        if (i < 65 || i >= 65 + n) Check(update[i] == output[i], "correction outside window");
        else if (n > 1) Check(update[i] != output[i], "missed correction");
    }
}
Check(prices.SequenceEqual(original), "input modified");
block.MaPeriod = 80;
var capped = block.Execute(prices);
block.MaPeriod = 50;
Check(capped.SequenceEqual(block.Execute(prices)), "upper bound");
block.MaPeriod = 0;
Check(block.Execute(prices).All(v => v == 0), "lower bound");
Console.WriteLine($"SmaDeviation OK. {checks} checks, all 50 periods.");
