using TSLabIndicators;

var block = new EhlersInverseFisherRSI();
int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
Check(block.RsiPeriod == 5 && block.WmaPeriod == 9, "Defaults");
foreach (var (n, m) in new[] { (1, 9), (0, 9), (5, 0), (5, -1) })
{
    try { new EhlersInverseFisherRSI { RsiPeriod = n, WmaPeriod = m }.Execute([]); throw new Exception("Invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { block.Execute(null!); throw new Exception("Null"); }
catch (ArgumentNullException) { checks++; }

// Direct decimal Wilder averages and an independently weighted window of raw RSI.
static double[] Reference(double[] source, int period, int width)
{
    var x = source.Select(v => double.IsNaN(v) ? 0m : (decimal)v).ToArray();
    var y = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    var rsi = new decimal[x.Length];
    decimal gain = 0, loss = 0;
    for (int i = 1; i < x.Length; i++)
    {
        decimal u = Math.Max(0, x[i] - x[i - 1]), d = Math.Max(0, x[i - 1] - x[i]);
        if (i <= period)
        {
            gain += u;
            loss += d;
            if (i < period) continue;
            gain /= period;
            loss /= period;
        }
        else
        {
            gain = ((period - 1) * gain + u) / period;
            loss = ((period - 1) * loss + d) / period;
        }
        rsi[i] = gain + loss == 0 ? 50 : 100 * gain / (gain + loss);
        decimal sum = 0, weights = 0;
        for (int j = 0; j < width && j <= i - period; j++)
        {
            sum += (width - j) * rsi[i - j];
            weights += width - j;
        }
        double e = Math.Exp((double)((sum / weights - 50) / 5));
        y[i] = (e - 1) / (e + 1);
    }
    return y;
}
void Compare(double[] input, int n, int m)
{
    var actual = new EhlersInverseFisherRSI { RsiPeriod = n, WmaPeriod = m }.Execute(input);
    var expected = Reference(input, n, m);
    Check(actual.Count == input.Length, "Length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (i < n) { Check(double.IsNaN(actual[i]), "Warm-up"); continue; }
        double err = Math.Abs(expected[i] - actual[i]);
        Check(err < 1e-10 && Math.Abs(actual[i]) < 1, $"Bar {i}, {n}/{m}: {actual[i]:R} vs {expected[i]:R}");
        maxError = Math.Max(maxError, err);
    }
}
foreach (int k in new[] { 0, 1, 5, 6, 8, 13 })
    Compare(Enumerable.Range(0, k).Select(i => (double)i).ToArray(), 5, 9);
var random = new Random(453);
double[] prices = Enumerable.Range(0, 768).Select(i => 82000 + random.Next(-200, 201) * 0.125).ToArray();
foreach (int n in new[] { 2, 3, 5, 7, 14, 50, 199, 200, 201, int.MaxValue })
    foreach (int m in new[] { 1, 2, 3, 8, 9, 10, 25, 99, 200, 201, 309, int.MaxValue })
        Compare(prices, n, m);
Compare([1, 2, double.NaN, 0, -3, double.NaN, 4, 1, 1, 2], 2, 3);
Check(block.Execute(Enumerable.Repeat(50d, 70).ToArray()).Skip(5).All(x => x == 0), "Flat from start");
double limit = Math.Tanh(5);
foreach (double scale in new[] { 1.0, 1e-13, double.Epsilon, 1e-304, 1e300 })
    foreach (int sign in new[] { -1, 1 })
    {
        var series = Enumerable.Range(0, 71).Select(i => sign * scale * Math.Min(i, 5)).ToArray();
        Check(block.Execute(series).Skip(5).All(v => Math.Abs(v - sign * limit) < 1e-14), "Direction");
    }
double[] flat = [9, 8, 7, 6, 5, .. Enumerable.Repeat(4d, 4000), 5];
var flatY = block.Execute(flat);
Check(flatY.Skip(5).Take(4000).All(x => Math.Abs(x + limit) < 1e-14), "Long decline then flat");
Check(flatY[^1] > flatY[^2], "Resume");
double[] mixed = [1, 3, 2, 2, 2, .. Enumerable.Repeat(2.0, 12000), 1];
var hold = block.Execute(mixed);
Check(hold.Skip(5).SkipLast(1).All(y => Math.Abs(y - Math.Tanh(5.0 / 3)) < 1e-13), "Flat ratio");
Check(hold[^1] < hold[^2], "Restart after flat");
double[] swing = [-1, 1, -1, 1, -1, 1, 1, 1, -1, 1, 0];
var baseLine = block.Execute(swing);
foreach (double scale in new[] { double.Epsilon, double.MaxValue, Math.ScaleB(1, 901), Math.ScaleB(1, -900) })
{
    var extreme = block.Execute(swing.Select(x => x * scale).ToArray());
    for (int i = 5; i < swing.Length; i++) Check(Math.Abs(extreme[i] - baseLine[i]) < 1e-13, "Scale");
}
var all = block.Execute(prices);
for (int i = 1; i < 180; ++i)
    Check(block.Execute(prices[..i]).SequenceEqual(all.Take(i)), "Future data");
Console.WriteLine($"Inverse Fisher RSI passed {checks} checks. Maximum absolute error {maxError:G6}.");
