using TSLabIndicators;

var block = new PFEv3();
if (block.PfePeriod != 9 || block.smooth != 5) throw new Exception("Defaults");
int checks = 0;
void Equal(double actual, double expected, double tolerance = 1e-10)
{
    ++checks;
    if (actual == expected || double.IsNaN(expected) && double.IsNaN(actual)) return;
    if (!double.IsFinite(actual) || !double.IsFinite(expected) || Math.Abs(actual - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {actual:R}");
}

// Sum segments forward with Hypot and use the explicit weighted mean.
// This checks initialization, sign, rounding and the full history.
void Check(double[] x, int n, int m)
{
    block.PfePeriod = n;
    block.smooth = m;
    var copy = x.ToArray();
    var result = block.Execute(x);
    if (!x.SequenceEqual(copy)) throw new Exception("Input changed");
    Equal(result.Count, x.Length);
    double average = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (i >= n)
        {
            double path = 0;
            for (int k = i - n; k < i; ++k)
                path += double.Hypot(1, x[k+1] - x[k]);
            double dy = x[i] - x[i-n];
            double score = Math.Sign(dy) * Math.Round(100 * double.Hypot(n, dy) / path);
            average = ((m - 1) * average + 2 * score) / (m + 1);
        }
        Equal(result[i], average);
    }
}

Check([], 9, 5);
Check([7, 8, 6, 9], 9, 5);
var prices = Enumerable.Range(0, 420).Select(i => 100 + 2 * Math.Sin(i / 3.0) + i % 13).ToArray();
if (args.Length != 0)
{
    using var day = System.Text.Json.JsonDocument.Parse(File.ReadAllText(args[0]));
    prices = day.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
}
var data = Enumerable.Range(0, 360).Select(i => (double)(i * i % 23 - 5)).ToArray();
for (int n = 2; n <= 20; ++n)
    for (int m = 2; m <= 20; ++m)
    {
        Check(data, n, m);
        Check(prices, n, m);
    }

block.PfePeriod = 2;
block.smooth = 3;
Equal(block.Execute([5, 3, 1, 3])[3], -25);
Equal(block.Execute([1, 3, 5, 3])[3], 25);
Equal(block.Execute([0, 1e-200, 2e-200])[2], 50);
Equal(block.Execute([-double.MaxValue, 0, double.MaxValue])[2], 50);
Equal(block.Execute([double.MaxValue, -double.MaxValue, double.MaxValue])[2], 0);
Equal(block.Execute([0, 2, 1])[2], 30.5);
foreach (int sign in new[] { -1, 1 })
{
    // At this scale the unit horizontal step is below double resolution.
    // 2/16 and 6/16 give exact halfway scores, 12.5 and 37.5.
    Equal(block.Execute([0, sign * 9e18, sign * 2e18])[2], sign * 6);
    Equal(block.Execute([0, sign * 11e18, sign * 6e18])[2], sign * 19);
    Equal(block.Execute([0, sign * 9e18, sign * 2.00001e18])[2], sign * 6.5);
    Equal(block.Execute([0, sign * 9e18, sign * 1.99999e18])[2], sign * 6);
}
var gap = block.Execute([0, 1, 2, double.NaN, 3, 4, 5, double.PositiveInfinity, 8, 8, 8]);
double[] expectedGap = [0, 0, 50, double.NaN, 0, 0, 50, double.NaN, 0, 0, 0];
for (int i = 0; i < gap.Count; ++i) Equal(gap[i], expectedGap[i]);
block.PfePeriod = 9;
block.smooth = 5;
var flatAfterRise = Enumerable.Range(0,320).Select(i => (double)Math.Min(i,100)).ToArray();
var rising = block.Execute(flatAfterRise);
Equal(rising[9], 100.0 / 3);
Equal(rising[109], rising[108] * 2 / 3);
Equal(rising[^1], 0, 1e-9);
Equal(block.Execute(flatAfterRise.Select(x => -x).ToArray())[^1], 0, 1e-9);
if (block.Execute(new double[200]).Any(x => x != 0)) throw new Exception("Flat input");
var snapshot = block.Execute(data);
var reset = block.Execute([.. prices, double.NaN, .. data]);
for (int i = 0; i < data.Length; ++i) Equal(reset[i+prices.Length+1], snapshot[i], 0);
for (int end = 1; end <= data.Length; end++)
{
    var part = block.Execute(data[..end]);
    for (int j = 0; j < end; j++) Equal(part[j], snapshot[j], 0);
}
Console.WriteLine($"Fractal efficiency with EMA: {checks} checks passed over 361 parameter combinations.");
