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
var block = new McGinleyDynamic();
Check(block.Length == 15 && block.Power == 4, "defaults");
Series(block.Execute(Array.Empty<double>()));
Series(block.Execute(new double[] { 12 }), 12);
Series(block.Execute(new double[] { 12, 14 }), 12, 14);
Series(block.Execute(new double[] { 100, 100, 90 }), 100, 100, 100 - 10 / (15 * 0.6561));
Series(block.Execute(new double[] { 100, 100, 110 }), 100, 100, 100 + 10 / (15 * 1.4641));
Series(block.Execute(new double[] { 100, 100, 30, 30, 31 }), 100, 100, 30, 30, 30 + 1 / (15 * Math.Pow(31.0 / 30, 4)));
Series(block.Execute(new double[] { 100, 100, 50 }), 100, 100, 50);
double nan = double.NaN;
foreach (double gap in new[] { nan, double.PositiveInfinity, double.NegativeInfinity, -10, 0 })
{
    Series(block.Execute(new[] { 4, 5, gap, 1, gap, 100, 100, 90 }), 4, 5, nan, 1, nan, 100, 100, 100 - 10 / (15 * 0.6561));
    Series(block.Execute(new[] { gap, gap, 2, 3 }), nan, nan, 2, 3);
}
block.Power = 1;
Series(block.Execute(new[] { 1e-120, 1e-120, double.MaxValue }), 1e-120, 1e-120, 1e-120 * (1 + 1.0 / 15));
var rng = new Random(85);
var prices = Enumerable.Range(0, 1501).Select(i => 48000 + rng.Next(-3000, 3001) / 8.0).ToArray();
double[] original = prices.ToArray();
double[] jumps = [100, 100, 40, 100, 180, 90, 90, 53, 300, 22, 52, 560, 14, 14, 13];
foreach (int n in Enumerable.Range(6, 25))
foreach (int p in Enumerable.Range(1, 5))
{
    block.Length = n;
    block.Power = p;
    foreach (var src in new[] { prices, jumps })
    {
        var line = block.Execute(src);
        Check(line.Count == src.Length, "length");
        decimal prev = 0;
        for (int i = 0; i < src.Length; i++)
        {
            decimal x = (decimal)src[i];
            if (i < 2) prev = x;
            else
            {
                decimal divisor = n;
                for (int j = 0; j < p; j++) divisor *= x / prev;
                prev += (x - prev) / Math.Max(1m, divisor);
                Check(line[i] >= Math.Min(line[i - 1], src[i]) && line[i] <= Math.Max(line[i - 1], src[i]), "overshoot");
            }
            Equal(line[i], (double)prev);
        }
        for (int count = 0; count <= Math.Min(40, src.Length); count++)
            Check(line.Take(count).SequenceEqual(block.Execute(src[..count])), "prefix");
        var other = block.Execute(Enumerable.Repeat(0.1, src.Length).ToArray());
        Check(other.All(x => x == 0.1) && line.SequenceEqual(block.Execute(src)), "state leaked");
    }
    var extremes = block.Execute(new[] { 1.0, double.MaxValue, double.Epsilon, double.MaxValue, double.MaxValue });
    Check(extremes[2] == double.Epsilon && extremes.All(x => double.IsFinite(x) && x > 0), "finite prices");
    var corrected = prices[..];
    corrected[63] += 150;
    var old = block.Execute(prices);
    var updated = block.Execute(corrected);
    Check(old.Take(63).SequenceEqual(updated.Take(63)) && old[63] != updated[63], "correction");
}
Check(prices.SequenceEqual(original), "input modified");
foreach (int bad in new[] { -1, 100 })
{
    block.Length = block.Power = bad;
    var clipped = block.Execute(prices);
    block.Length = bad < 0 ? 6 : 30;
    block.Power = bad < 0 ? 1 : 5;
    Check(clipped.SequenceEqual(block.Execute(prices)), "bounds");
}
Console.WriteLine($"McGinleyDynamic OK. {checks} checks, 125 parameter pairs.");
