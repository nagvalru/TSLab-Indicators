using TSLabIndicators;

var block = new LaguerreRSIvar();
if (block.Gamma != 0.6 || block.RSIPeriod != 8 || block.RSIDataLevel != 0 || !block.Smooth)
    throw new Exception("defaults");

long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}
void Compare(IList<double> values, IList<double> expected, double tolerance = 0)
{
    Check(values.Count, expected.Count);
    for (int i = 0; i < values.Count; ++i) Check(values[i], expected[i], tolerance);
}

// Independent definition in absolute levels, summing a fresh window in decimal.
static double[] Reference(double[] source, decimal g, int n, int pair, bool smooth)
{
    var y = new double[source.Length];
    var d = new decimal[y.Length];
    decimal p = 0, q = 0, r = 0, s = 0, previous = 0, older = 0;
    int start = 0;
    for (int i = 0; i < y.Length; i++)
    {
        if (!double.IsFinite(source[i]))
        {
            y[i] = double.NaN;
            start = i + 1;
            continue;
        }
        decimal x = (decimal)source[i];
        if (i == start)
        {
            p = q = r = s = x;
            previous = older = 0;
        }
        decimal a = (1 - g) * x + g * p;
        decimal b = p + g * (q - a);
        decimal c = q + g * (r - b);
        decimal f = r + g * (s - c);
        (p, q, r, s) = (a, b, c, f);
        d[i] = pair switch { 0 => a - b, 1 => b - c, _ => c - f };
        decimal sum = 0, magnitude = 0;
        for (int j = Math.Max(start, i - n + 1); j <= i; ++j)
        {
            sum += d[j];
            magnitude += Math.Abs(d[j]);
        }
        decimal raw = magnitude == 0 ? 0 : 50 * (1 + sum / magnitude);
        y[i] = (double)(smooth ? (raw + 2 * previous + older) / 4 : raw);
        older = previous;
        previous = raw;
    }
    return y;
}

Check(block.Execute(Array.Empty<double>()).Count, 0);
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
foreach (var invalid in new LaguerreRSIvar[]
{
    new() { Gamma = -0.01 }, new() { Gamma = 1.01 }, new() { Gamma = double.NaN },
    new() { Gamma = double.PositiveInfinity }, new() { RSIDataLevel = -1 }, new() { RSIDataLevel = 3 },
    new() { RSIPeriod = 0 }, new() { RSIPeriod = 21 }
})
{
    try { invalid.Execute(new[] { 1d }); throw new Exception("range"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

// The old zero seed created 25, 75, 100 on bars 9 through 11 of both rows.
Compare(block.Execute(Enumerable.Repeat(100d, 500).ToArray()), new double[500]);
Compare(block.Execute(Enumerable.Range(0, 500).Select(i => 600d - i).ToArray()), new double[500]);
Compare(block.Execute(new[] { 10d, 11, 12, 13 }), new[] { 0d, 25, 75, 100 });
var simple = new LaguerreRSIvar { Gamma = 0, RSIPeriod = 2, Smooth = false };
Compare(simple.Execute(new[] { 10d, 13, 12, 12, 12 }), new[] { 0d, 100, 75, 0, 0 });
Compare(simple.Execute(new[] { 10d, 13, 13, 13 }), new[] { 0d, 100, 100, 0 });
var gap = new[] { 9d, 8, double.NaN, 10, 11, 12, 13, double.PositiveInfinity, 8, 7 };
Compare(block.Execute(gap), new[] { 0d, 0, double.NaN, 0, 25, 75, 100, double.NaN, 0, 0 });
double max = double.MaxValue;
Compare(simple.Execute(new[] { -max, max, -max, max }), new[] { 0d, 100, 50, 50 });
Compare(simple.Execute(new[] { 0d, double.Epsilon, 0 }), new[] { 0d, 100, 50 });

// A mathematical tie is zero even when roundoff leaves a tiny positive
// residual. An actual one-ulp move above the same price is still positive.
foreach (var (g, x, y) in new[] { (.6, 80d, 104d), (.3, 105d, 102d), (.4, 105d, 101d), (.7, 80d, 108d) })
{
    var edge = new LaguerreRSIvar { Gamma = g, RSIPeriod = 1, Smooth = false };
    foreach (var last in new[] { y, Math.BitDecrement(y), Math.BitIncrement(y) })
    {
        double[] feed = [100, x, last, double.NaN, 100, x, last];
        var values = edge.Execute(feed);
        Check(values[2], last > y ? 100 : 0);
        Check(values[6], values[2]);
    }
}
Compare(new LaguerreRSIvar { RSIPeriod = 1 }.Execute(new[] { 100d, 80, 104, 104 }),
    new[] { 0d, 0, 0, 25 });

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
var original = real.ToArray();
var withGap = real.ToArray();
withGap[12] = withGap[75] = double.NaN;
withGap[32] = double.NegativeInfinity;
foreach (int pair in new[] { 0, 1, 2 })
foreach (int n in Enumerable.Range(1, 20))
foreach (bool smoothing in new[] { false, true })
foreach (decimal g in Enumerable.Range(0, 11).Select(j => j / 10m).Append(.375m))
{
    var h = new LaguerreRSIvar { Gamma = (double)g, RSIPeriod = n, RSIDataLevel = pair, Smooth = smoothing };
    foreach (var sample in new[] { real, withGap })
        Compare(h.Execute(sample), Reference(sample, g, n, pair, smoothing), 1e-8);
    if (n is 1 or 8 or 20)
    {
        var complete = h.Execute(withGap);
        foreach (int i in new[] { 1, 2, 7, 8, 9, 12, 13, 14, 33, 75, 76, 80, 120 })
            Compare(h.Execute(withGap[..i]), complete.Take(i).ToArray());
        Compare(h.Execute(withGap), complete);
    }
}
Compare(real, original);
var moved = new[] { 1d, 4, 3, 10, 6, 8, 8, 7 };
Compare(block.Execute(moved), block.Execute(moved.Select(x => x + 1e12).ToArray()));
foreach (int k in new[] { -800, 800 })
    Compare(block.Execute(moved), block.Execute(moved.Select(x => Math.ScaleB(x, k)).ToArray()), 1e-12);
double panel = .6;
for (int i = 6; i <= 10; ++i, panel += .1)
    Compare(new LaguerreRSIvar { Gamma = panel }.Execute(real), new LaguerreRSIvar { Gamma = i / 10d }.Execute(real));
Compare(new LaguerreRSIvar { Gamma = Math.BitIncrement(1d) }.Execute(real), new double[real.Length]);
Console.WriteLine($"LaguerreRSIvar OK: {checks} checks, {real.Length} BTCUSDT closes");
