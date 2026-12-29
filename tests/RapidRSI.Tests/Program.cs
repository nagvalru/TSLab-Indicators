using TSLabIndicators;

var block = new RapidRSI();
if (block.Period != 20) throw new Exception("Default period");
long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || value < 0 || value > 100 || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Reading {checks}: actual {value:R}, expected {expected:R}");
    checks++;
}
void Match(IList<double> actual, IList<double> expected, double tolerance = 0)
{
    if (actual.Count != expected.Count) throw new Exception("Length");
    for (int i = 0; i < actual.Count; i++) Check(actual[i], expected[i], tolerance);
}
const double NA = double.NaN;
Match(block.Execute(Array.Empty<double>()), []);
foreach (int p in new[] { -1, 0 })
{
    try { new RapidRSI { Period = p }.Execute([1, 2]); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("Null accepted"); }
catch (ArgumentNullException) { }
block.Period = int.MaxValue;
Match(block.Execute([5, 6, 2]), [NA, NA, NA]);
block.Period = 3;
Match(block.Execute([100, 101, 99, 100]), [NA, NA, NA, 50]);
Match(block.Execute([100, 100, 100, 100, 100]), [NA, NA, NA, 50, 50]);
Match(block.Execute([100, 102, 101, 104]), [NA, NA, NA, 500d / 6], 1e-13);
Match(block.Execute([100, 101, 103, 105, 105, 105, 105, 99, 104, 100]),
    [NA, NA, NA, 100, 100, 100, 50, 0, 500d / 11, 100d / 3], 1e-13);
foreach (double gap in new[] { NA, double.PositiveInfinity, double.NegativeInfinity })
{
    Match(block.Execute([4, 3, 2, 1, gap, 5, 8, 8, 7, 7]), [NA, NA, NA, 0, NA, NA, NA, NA, 75, 0]);
}
foreach (double last in new[] { Math.BitIncrement(100), Math.BitDecrement(100) })
{
    var edge = block.Execute([100, 101, 99, last]);
    if (Math.Sign(edge[3] - 50) != Math.Sign(last - 100)) throw new Exception("Roundoff at 50");
}
block.Period = 1;
Match(block.Execute([1, 2, 2, 1, NA, -4, -3]), [NA, 100, 50, 0, NA, NA, 100]);
block.Period = 2;
Match(block.Execute([1e150, 0, 3, 2, 2, 2]), [NA, NA, 0, 75, 0, 50], 1e-12);
double m = double.MaxValue;
Match(block.Execute([-m, m, 0, 0, m, -m]), [NA, NA, 200d / 3, 0, 100, 100d / 3], 1e-12);
Match(block.Execute([0, double.Epsilon, double.Epsilon, 0]), [NA, NA, 100, 0]);

// BTCUSDT, 1 minute, 2026-12-10 13:00 to 15:10 UTC.
double[] real = [
    48255.2, 48237.1, 48275.3, 48350, 48497.6, 48416.1, 48309.1, 48364.1, 48346.4, 48355.3,
    48370.9, 48362.7, 48391.9, 48402.7, 48392, 48364.4, 48419, 48459.1, 48501.1, 48512.6,
    48493.7, 48459.1, 48435.8, 48415.2, 48460.9, 48431.1, 48448, 48345.4, 48421.8, 48479,
    48109.9, 48186.6, 48086.9, 48069.9, 48012.2, 48140.9, 48092.6, 48065.1, 48069.5, 48099,
    48037.1, 47930.2, 48008.8, 48069.8, 48045.5, 48118, 48136.9, 48064.7, 48101.6, 48000.2,
    47968.8, 47995.8, 48043.6, 48059.3, 48060.9, 48072.4, 48074.1, 48177, 48153.1, 48120.7,
    48151, 48169.3, 48154.6, 48290.4, 48327.1, 48221.8, 48144, 48264, 48299.4, 48211.8,
    48207.8, 48167.7, 48182.5, 48237, 48205, 48234.8, 48206.1, 48208.8, 48234.5, 48330.9,
    48386.8, 48338.5, 48326.6, 48395.7, 48344, 48360, 48278.7, 48317.6, 48314.1, 48338,
    48516.3, 48495.3, 48415.2, 48182.4, 48149.5, 48207.5, 48091.7, 48118.8, 48207.2, 48116.1,
    48196.2, 48184.5, 48258.3, 48205, 48128.6, 48219.9, 48141.8, 48075.7, 47985.5, 48123.9,
    48148.8, 48209.6, 48164.7, 48163.3, 48127.9, 48219.8, 48239.1, 48136.7, 47940.7, 47858.5,
    47912.2, 47629.1, 47541.8, 47501.5, 47611.4, 47576.4, 47461.5, 47436.3, 47455.9, 47630.5,
    47625.8
];

// Independent definition: recompute the full path in decimal, using
// 50 + 50 * net change / total absolute change.
static double[] Expected(double[] x, int n)
{
    var result = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    decimal[] v = x.Select(p => double.IsFinite(p) ? (decimal)p : 0).ToArray();
    int start = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i])) { start = i + 1; continue; }
        if (i - start < n) continue;
        decimal total = 0;
        for (int j = i - n + 1; j <= i; ++j) total += Math.Abs(v[j] - v[j - 1]);
        result[i] = total == 0 ? 50 : (double)(50 + 50 * (v[i] - v[i - n]) / total);
    }
    return result;
}

var random = new Random(228);
double[] noise = Enumerable.Range(0, 820).Select(i => (double)random.Next(-25, 27)).ToArray();
var gaps = noise.ToArray();
foreach (int i in new[] { 0, 1, 17, 100, 500, 819 }) gaps[i] = NA;
foreach (var x in new[] { real, noise, gaps })
{
    var copy = x.ToArray();
    foreach (int n in Enumerable.Range(1, 201).Concat(new[] { 257, 513, 819, 820, 821 }))
    {
        block.Period = n;
        var full = block.Execute(x);
        Match(full, Expected(x, n), 1e-8);
        if (n is 1 or 3 or 20 or 50 or 100 or 129 or 200 or 513)
        {
            foreach (int size in new[] { 1, 2, n, n + 1, 2 * n - 1, 2 * n, 2 * n + 1, 57, 123, x.Length - 1 })
            {
                if (size <= x.Length) Match(block.Execute(x[..size]), full.Take(size).ToArray());
            }
            Match(block.Execute(x), full);
        }
    }
    if (!copy.SequenceEqual(x)) throw new Exception("Input mutated");
}
Console.WriteLine($"RapidRSI OK: {checks} checks, {real.Length} BTCUSDT closes");
