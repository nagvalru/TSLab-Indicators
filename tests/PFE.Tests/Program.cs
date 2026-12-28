using TSLabIndicators;

var block = new PFE();
if (block.PfePeriod != 9 || block.MaPeriod != 5) throw new Exception("Defaults");
int checks = 0;
void Equal(double actual, double expected)
{
    ++checks;
    if (actual == expected || double.IsNaN(expected) && double.IsNaN(actual)) return;
    if (!double.IsFinite(actual) || !double.IsFinite(expected) || Math.Abs(actual - expected) > 2e-12)
        throw new Exception($"Expected {expected:R}, got {actual:R}");
}

// Independent reference: sum gains and losses separately in decimal,
// and blend the previous and current values with integer weights.
void Check(double[] x, int n, int m)
{
    block.PfePeriod = n;
    block.MaPeriod = m;
    var result = block.Execute(x);
    Equal(result.Count, x.Length);
    decimal average = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (i >= n)
        {
            decimal up = 0, down = 0;
            for (int j = i; j > i - n; --j)
            {
                decimal move = (decimal)x[j] - (decimal)x[j - 1];
                up += Math.Max(0, move);
                down -= Math.Min(0, move);
            }
            decimal ratio = up + down == 0 ? 0 : (up - down) / (up + down);
            average = ((m - 1) * average + 2 * ratio) / (m + 1);
        }
        Equal(result[i], (double)average);
        if (Math.Abs(result[i]) > 1) throw new Exception("Range");
    }
}

Check([], 9, 5);
Check([1, 2, 3], 9, 5);
double[] prices = [47584.1, 47447.3, 47433, 47523, 47544.8, 47606, 47627.8, 47639.9, 47628, 47620.7, 47574, 47599.7, 47604.2, 47668.1, 47704.7, 47663, 47604.7, 47601.3, 47534.4, 47566.6, 47652.1, 47699.5, 47682.7, 47649.1, 47652.9, 47645, 47612.3, 47619.4, 47581.5, 47529.1, 47573.3, 47551.3, 47461.8, 47461.2, 47543.7, 47577.8, 47639.9, 47675, 47676.1, 47640.8, 47592.8, 47570, 47633.7, 47646, 47687.2, 47643.6, 47659.2, 47667.9];
var data = Enumerable.Range(0, 159).Select(i => (double)(i * i % 23 - 5)).ToArray();
double[] small = Enumerable.Range(0, 48).Select(i => Math.Min(i, 22) * 1e-12).ToArray();
for (int n = 2; n <= 20; ++n)
    for (int m = 2; m <= 20; ++m)
    {
        Check(data, n, m);
        Check(prices, n, m);
        Check(small, n, m);
        Check(Enumerable.Repeat(50_000d, 25).ToArray(), n, m);
    }

block.PfePeriod = block.MaPeriod = 2;
Equal(block.Execute([5, 3, 1])[2], -2.0 / 3);
Equal(block.Execute([0, 1e-200, 2e-200])[2], 2.0 / 3);
Equal(block.Execute([-double.MaxValue, 0, double.MaxValue])[2], 2.0 / 3);
Equal(block.Execute([double.MaxValue, -double.MaxValue, double.MaxValue])[2], 0);
var gap = block.Execute([0, 1, 2, double.NaN, 3, 4, 5, double.PositiveInfinity, 8, 8, 8]);
double[] expected = [0, 0, 2.0 / 3, double.NaN, 0, 0, 2.0 / 3, double.NaN, 0, 0, 0];
for (int i = 0; i < gap.Count; ++i) Equal(gap[i], expected[i]);
var before = block.Execute([1e16, 0, 1, 2, 3]);
Equal(before[3], 4.0 / 9);
var snapshot = block.Execute(prices);
for (int end = 1; end <= prices.Length; end++)
{
    var part = block.Execute(prices[..end]);
    for (int j = 0; j < end; j++) Equal(part[j], snapshot[j]);
}
Console.WriteLine($"Directional efficiency: {checks} checks passed over 361 parameter combinations.");
