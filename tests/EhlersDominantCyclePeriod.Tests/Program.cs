using TSLabIndicators;

var block = new EhlersDominantCyclePeriod();
Check(block.Execute(Array.Empty<double>()).Count == 0, "Empty input");
try { block.Execute(null!); throw new Exception("Null input"); }
catch (ArgumentNullException) { }
foreach (double level in new[] { 0, 1, 75, 1e-200, 1e200, -double.MaxValue, double.Epsilon })
    Check(block.Execute(Enumerable.Repeat(level, 1000).ToArray()).All(x => x == 10), "Flat input");
Check(block.Execute([1, double.NaN, 2, 4, 6]).SequenceEqual(block.Execute([1, 0, 2, 4, 6])), "Missing value");

double maxError = 0;
foreach (int cycle in new[] { 8, 10, 16, 20, 30, 40, 50, 60 })
{
    double[] prices = Enumerable.Range(0, 2000).Select(i =>
        100 + Math.Round(10000 * Math.Sin(2 * Math.PI * i / cycle)) / 1024).ToArray();
    var line = block.Execute(prices);
    Check(line.All(x => x >= 6 - 1e-12 && x <= 50 + 1e-12), "Limits");
    Check(Math.Abs(line.TakeLast(500).Average() - Math.Min(50, cycle)) < 0.4, "Cycle length");
    foreach (var n in new[] { 1, 2, 3, 7, 10, 100, 1999 })
        Check(line.Take(n).SequenceEqual(block.Execute(prices[..n])), "Prefix changed");
    foreach (var scale in new[] { 1e-200, 1e-10, 1e200, -1.0 })
    {
        var scaled = block.Execute(prices.Select(x => x * scale).ToArray());
        Check(line.Zip(scaled).All(v => Math.Abs(v.First - v.Second) < 1e-8), "Scale");
    }
    Check(line.SequenceEqual(block.Execute(prices.Select(v => v + 1048576).ToArray())), "Level shift");
    var expected = Reference(prices[..300]);
    for (int i = 0; i < expected.Length; i++)
    {
        var error = Math.Abs(expected[i] - line[i]);
        maxError = Math.Max(maxError, error);
        Check(error < 1e-8, $"Reference at cycle {cycle}, bar {i}: {error}");
    }
}
double[] six = [100, 101, 101, 100, 99, 99];
var shortWave = Enumerable.Range(0, 1800).Select(i => six[i % 6]).ToArray();
var shortResult = block.Execute(shortWave);
Check(shortResult.SequenceEqual(block.Execute(shortWave.Select(v => v - 100).ToArray())), "Short cycle alignment");
Check(shortResult.TakeLast(500).Average() > 10, "Reassess the documented six-bar limitation");
double[] jump = [0, 1, 2, 5, 1, 1e200, -1e200, 1e200, 1e200, 0, 0, 0, 1e199];
var big = block.Execute(jump);
Check(big.All(double.IsFinite) && big.Take(5).SequenceEqual(block.Execute(jump[..5])), "Scale transition");
Check(big.Zip(block.Execute(jump.Select(x => x * 1e-200).ToArray())).All(v => Math.Abs(v.First - v.Second) < 1e-8), "Rescaled state");
Console.WriteLine($"Dominant period passed. Maximum absolute error {maxError:G6}.");

static double[] Reference(double[] prices)
{
    var x = prices.Select(v => (decimal)v).ToArray();
    var smooth = Enumerable.Repeat(x[0], 6).ToList();
    var d = new List<decimal>(new decimal[6]);
    var i1 = new List<decimal>(new decimal[6]);
    var q1 = new List<decimal>(new decimal[6]);
    decimal period = 10, prevI = 0, prevQ = 0, real = 0, imag = 0;
    var output = new double[x.Length];
    for (int i = 0; i < x.Length; i++)
    {
        int j = i + 6;
        decimal H(List<decimal> a) =>
            (0.0962m * a[j] + 0.5769m * a[j - 2] - 0.5769m * a[j - 4] - 0.0962m * a[j - 6])
            * (0.075m * period + 0.54m);
        smooth.Add((4 * x[i] + 3 * x[Math.Max(0, i - 1)] + 2 * x[Math.Max(0, i - 2)] + x[Math.Max(0, i - 3)]) / 10);
        d.Add(H(smooth));
        i1.Add(d[j - 3]);
        q1.Add(H(d));
        decimal ip = (i1[j] - H(q1) + 4 * prevI) / 5;
        decimal qp = (q1[j] + H(i1) + 4 * prevQ) / 5;
        real = (ip * prevI + qp * prevQ + 4 * real) / 5;
        imag = (ip * prevQ - qp * prevI + 4 * imag) / 5;
        prevI = ip;
        prevQ = qp;
        if (Math.Min(Math.Abs(real), Math.Abs(imag)) > 1e-12m * Math.Max(Math.Abs(real), Math.Abs(imag)))
        {
            decimal raw = (decimal)(Math.Tau / Math.Atan2((double)imag, (double)real));
            raw = Math.Clamp(raw, 0.67m * period, 1.5m * period);
            period = (Math.Clamp(raw, 6m, 50m) + 4 * period) / 5;
        }
        output[i] = (double)period;
    }
    return output;
}
static void Check(bool success, string reason)
{
    if (!success) throw new Exception(reason);
}
