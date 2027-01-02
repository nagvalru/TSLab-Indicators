using TSLabIndicators;

var block = new EhlersStochasticCG();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(block.CGLength == 10 && block.StochLength == 8, "default periods");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }
foreach (int n in new[] { -1, 0, 1 })
foreach (bool first in new[] { false, true })
{
    block.CGLength = first ? n : 10;
    block.StochLength = first ? 8 : n;
    try { block.Execute([]); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException e) { Check(e.ParamName == (first ? "CGLength" : "StochLength"), "parameter"); }
}

IList<double> Run(double[] x, int n = 2, int m = 2)
{
    block.CGLength = n;
    block.StochLength = m;
    var y = block.Execute(x);
    Check(y.Count == x.Length, "length");
    return y;
}

// Reload each window from scratch using decimal arithmetic on integer data.
void Compare(double[] x, int n, int m)
{
    var y = Run(x, n, m);
    decimal[] cg = new decimal[x.Length];
    for (int i = 0; i < x.Length; i++)
    {
        if (i >= n - 1)
        {
            decimal sum = 0, weighted = 0;
            for (int j = 0; j < n; j++)
            {
                decimal price = double.IsNaN(x[i - j]) ? 0m : (decimal)x[i - j];
                sum += price;
                weighted += (j + 1) * price;
            }
            cg[i] = sum == 0 ? 0 : -weighted / sum;
        }
        if (i < n + m - 2)
        {
            Check(double.IsNaN(y[i]), "warm-up");
            continue;
        }
        decimal low = cg[i], high = cg[i];
        for (int k = 1; k < m; k++)
        {
            low = Math.Min(low, cg[i - k]);
            high = Math.Max(high, cg[i - k]);
        }
        double expected = high == low ? 50 : (double)(100 * (cg[i] - low) / (high - low));
        double error = Math.Abs(y[i] - expected);
        Check(y[i] is >= 0 and <= 100 && error < 1e-12, $"bar {i}, {n}/{m}: {expected:R} vs {y[i]:R}");
        maxError = Math.Max(error, maxError);
    }
}
double[] basic = [1, 1, 2, 4, 2, 1];
double[] expected = [double.NaN, double.NaN, 100, 50, 0, 50];
Check(Run([]).Count == 0, "empty");
Check(Run([1, 2]).All(double.IsNaN), "short");
Check(Run(basic, int.MaxValue, int.MaxValue).All(double.IsNaN), "huge periods");
foreach (int e in new[] { -1074, -1022, -48, 0, 875, 1021 })
foreach (int sign in new[] { -1, 1 })
    Check(Run(basic.Select(v => sign * Math.ScaleB(v, e)).ToArray()).SequenceEqual(expected), "scale");
foreach (var (value, wanted) in new[] { (Math.BitDecrement(1d), 0), (1d, 50), (Math.BitIncrement(1d), 100) })
{
    Check(Run([1, 1, value])[2] == wanted, "adjacent");
    Check(Run([1, 1, value, double.MaxValue, double.Epsilon])[2] == wanted, "wide adjacent");
}
Check(Run([1, -1, 1, 2, 3]).Skip(2).SequenceEqual([50d, 0, 0]), "zero sum");
Check(Run([1, -1, Math.BitIncrement(1d)])[2] == 100, "positive sum");
Check(Run([1, -1, Math.BitDecrement(1d)])[2] == 0, "negative sum");
Check(Run([1, double.NaN, 2, 3]).SequenceEqual(Run([1, 0, 2, 3])), "missing");
Check(Run([1, double.PositiveInfinity, 2, 3, 5]).Take(4).All(double.IsNaN), "infinite");
Check(Run([1, double.PositiveInfinity, 2, 3, 5])[4] == Run([2, 3, 5])[2], "recovery");
foreach (double v in new[] { 0d, 1d, -12d, double.MaxValue, double.Epsilon })
    Check(Run(Enumerable.Repeat(v, 1200).ToArray(), 10, 8).Skip(16).All(z => z == 50), "constant");
var rng = new Random(460);
double[] prices = Enumerable.Range(0, 620).Select(i => (double)rng.Next(80000, 83500)).ToArray();
double[] signed = Enumerable.Range(0, 620).Select(i => i % 23 == 0 ? double.NaN : rng.Next(-7, 8)).ToArray();
foreach (int n in new[] { 2, 3, 7, 10, 25, 100, 199, 200, 201 })
foreach (int m in new[] { 2, 3, 8, 10, 27, 105, 199, 200, 201 })
{
    Compare(prices, n, m);
    Compare(signed, n, m);
}
var prefix = Run(prices, 10, 8);
Check(Run([..prices, double.MaxValue, double.Epsilon], 10, 8).Take(prices.Length).SequenceEqual(prefix), "prefix");
Check(Run([..prices, ..Enumerable.Repeat(50d, 75000)], 10, 8).Skip(prices.Length + 16).All(v => v == 50), "long flat tail");
Console.WriteLine($"Ehlers Stochastic CG passed {checks} checks. Maximum absolute error {maxError:G8}.");
