using TSLabIndicators;

var block = new EhlersSuperSmoother();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(block.Period == 10 && !block.CurrentOnly, "defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }

IList<double> Run(double[] x, int period = 10, bool current = false)
{
    block.Period = period;
    block.CurrentOnly = current;
    var y = block.Execute(x);
    Check(y.Count == x.Length, "length");
    return y;
}
foreach (bool current in new[] { false, true })
{
    foreach (int p in new[] { -1, 0, current ? 0 : 1 })
    {
        try { Run([], p, current); throw new Exception("invalid period"); }
        catch (ArgumentOutOfRangeException e) { Check(e.ParamName == "Period", "period error"); }
    }
    Check(Run([], 10, current).Count == 0, "empty");
    double[] seed = [100, 102, 108, 97, 111, 90];
    double[] target = current ? [100, 102, 108, 97, 96.02107950669482, 94.09400152518475]
        : [100, 102, 103.582065807721, 103.95870222269997, 104.12404682871532, 103.27445344264437];
    for (int i = 1; i <= seed.Length; i++)
        Check(Run(seed[..i], 10, current).Zip(target).All(v => Math.Abs(v.First - v.Second) < 1e-12), "seed");
    foreach (int p in new[] { current ? 1 : 2, 3, 5, 10, 15, 70, 199, 200, 201, int.MaxValue })
    {
        foreach (var x in new[] { 0.0, -13.1, double.MaxValue, -double.MaxValue, double.Epsilon })
            Check(Run(Enumerable.Repeat(x, 1000).ToArray(), p, current).All(v => v == x), "constant");
    }
    // A unit impulse after both seeds. Constants computed with a 92-digit reference.
    double impulse = Run([0, 0, 0, 0, 1], int.MaxValue, current)[4];
    Check(Math.Abs(impulse / (current ? 8.560517216848795e-18 : 4.2802586084243975e-18) - 1) < 2e-15, "long period");
    var prices = Enumerable.Range(0, 360).Select(i => (double)((i * 371) % 147 - i % 23 - 63)).ToArray();
    var normal = Run(prices, 10, current);
    foreach (int scale in new[] { -1000, -930, 0, 925, 1000 })
    {
        var scaled = Run(prices.Select(v => Math.ScaleB(v, scale)).ToArray(), 10, current);
        Check(scaled.SequenceEqual(normal.Select(v => Math.ScaleB(v, scale))), "scale");
    }
    Check(Run([..prices, double.MaxValue, double.Epsilon], 10, current).Take(prices.Length).SequenceEqual(normal), "prefix");
    foreach (int p in Enumerable.Range(current ? 1 : 2, current ? 201 : 200))
    {
        // Direct second-order recurrence on levels, independent of the difference
        // equation used in the filter. Work in decimal on a bounded integer series.
        double q = Math.Sqrt(2) * Math.PI / p;
        double a = Math.Exp(-q);
        decimal c2 = (decimal)(2 * a * Math.Cos(q)), c3 = -(decimal)(a * a);
        decimal c1 = 1 - c2 - c3;
        var y = Run(prices, p, current);
        decimal last = 0, prior = 0;
        for (int i = 0; i < prices.Length; i++)
        {
            decimal x = (decimal)prices[i];
            decimal z = i == 0 || current ? x : (x + (decimal)prices[i - 1]) / 2;
            decimal expected = i < (current ? 4 : 2) ? x : c1 * z + c2 * last + c3 * prior;
            double error = Math.Abs(y[i] - (double)expected);
            maxError = Math.Max(maxError, error);
            Check(error < 1e-8, $"period {p} index {i} error {error:R}");
            prior = last;
            last = expected;
        }
    }
}
Check(Run([1, 2, double.NaN, 4, 5]).SequenceEqual(Run([1, 2, 0, 4, 5])), "default NaN");
double[] tail = [40, 35, 29, 19, 51, 60, 65];
var gap = Run([1, 2, 3, 4, 5, double.NaN, double.NaN, .. tail], 15, true);
Check(double.IsNaN(gap[5]) && double.IsNaN(gap[6]) && gap.Skip(7).SequenceEqual(Run(tail, 15, true)), "restart");
Check(Math.Abs(Run([100, 102, 108, 97, 111], 1, true)[4] - 111.0881023567432) < 1e-12, "one");
Console.WriteLine($"Ehlers Two-Pole SuperSmoother passed {checks} checks. Maximum absolute error {maxError:G8}.");
