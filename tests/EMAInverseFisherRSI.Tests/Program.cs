using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}

// Reference implementation: separate gain/loss EMAs, smooth RSI in
// its original 0..100 scale, then use the exponential formula.
static double[] Reference(double[] prices, int n, int m)
{
    var output = new double[prices.Length];
    double up = 0, down = 0, avg = 0, total = 0, last = 0;
    int count = 0;
    for (int i = 0; i < prices.Length; ++i)
    {
        if (!double.IsFinite(prices[i]))
        {
            output[i] = double.NaN;
            up = down = total = avg = 0;
            count = 0;
            continue;
        }
        double change = count == 0 ? 0 : prices[i] - last;
        last = prices[i];
        double w = 2.0 / (n + 1);
        up = w * Math.Max(0, change) + (1 - w) * up;
        down = w * Math.Max(0, -change) + (1 - w) * down;
        double rsi = up + down == 0 ? 50 : 100 * up / (up + down);
        if (++count <= m)
        {
            total += rsi;
            avg = total / count;
        }
        else avg = ((m - 1) * avg + 2 * rsi) / (m + 1);
        double e = Math.Exp((avg - 50) / 5);
        output[i] = count < 3 ? 0 : (e - 1) / (e + 1);
    }
    return output;
}

var indicator = new EMAInverseFisherRSI();
Check(indicator.RSI_Period == 5 && indicator.MA_Period == 9, "defaults");
Check(indicator.Execute(Array.Empty<double>()).Count == 0, "empty");
Check(indicator.Execute(new double[] { 4, 3 }).SequenceEqual(new double[2]), "initial bars");
Check(indicator.Execute(new double[500]).All(x => x == 0), "flat");
Check(indicator.Execute(new double[] { 1, 2, 3 })[2] == Math.Tanh(10.0 / 3), "rising");
Check(indicator.Execute(new double[] { 1, 0, -1 })[2] == -Math.Tanh(10.0 / 3), "falling");
var broken = new double[] { 7, 5, 6, double.NaN, 1, 2, 3, 5, double.NegativeInfinity, 8, 2, 9 };
var after = indicator.Execute(broken);
Check(double.IsNaN(after[3]) && double.IsNaN(after[8]), "gap");
Check(after.Skip(4).Take(4).SequenceEqual(indicator.Execute(broken[4..8])), "reset");
Check(after.Skip(9).SequenceEqual(indicator.Execute(broken[9..])), "reset after infinity");

var random = new Random(240);
double x = 50;
double[] prices = Enumerable.Range(0, 1440)
    .Select(j => x += j % 19 == 0 ? 0 : random.Next(-120, 121) / 16.0).ToArray();
double[] original = prices.ToArray();
for (int n = 3; n <= 25; ++n)
for (int m = 3; m <= 50; ++m)
{
    indicator.RSI_Period = n;
    indicator.MA_Period = m;
    var actual = indicator.Execute(prices);
    var expected = Reference(prices, n, m);
    Check(actual.Count == prices.Length, "length");
    for (int j = 0; j < actual.Count; j++)
    {
        if (!(Math.Abs(actual[j] - expected[j]) < 1e-11 && Math.Abs(actual[j]) < 1))
            throw new InvalidOperationException($"RSI {n} EMA {m} bar {j}: {actual[j]:R} vs {expected[j]:R}");
        ++checks;
    }
    foreach (int length in new[] { 1, 2, 3, m - 1, m, m + 1, 127, 1439 })
        Check(indicator.Execute(prices[..length]).SequenceEqual(actual.Take(length)), "past changed");
}
Check(prices.SequenceEqual(original), "mutated input");
foreach (var (n, m) in new[] { (2,9), (26,9), (5,2), (5,51) })
{
    try
    {
        new EMAInverseFisherRSI { RSI_Period = n, MA_Period = m }.Execute(prices);
        throw new InvalidOperationException("invalid period");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
indicator = new();
var huge = new[] { double.MaxValue, -double.MaxValue, 0, 0, double.MaxValue };
var normalized = new double[] { 1, -1, 0, 0, 1 };
var small = normalized.Select(v => v * double.Epsilon).ToArray();
foreach (var values in new[] { huge, small })
    Check(indicator.Execute(values).Zip(indicator.Execute(normalized)).All(p => Math.Abs(p.First - p.Second) < 1e-12), "scale");
var longFlat = new double[6000];
longFlat[0] = -1;
longFlat[^1] = -1;
var hold = indicator.Execute(longFlat);
Check(hold[5998] > .99 && hold[^1] < hold[5998], "prolonged flat");
Check(indicator.Execute(new double[] { 1, 1, 1, 1, Math.BitIncrement(1) })[^1] > 0, "one step up");
Check(indicator.Execute(new double[] { 1, 1, 1, 1, Math.BitDecrement(1) })[^1] < 0, "one step down");
Console.WriteLine($"EMA Inverse Fisher RSI: {checks} checks passed");
