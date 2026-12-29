using TSLabIndicators;

var block = new CenteredWilderRSI();
if (block.RSIperiod != 5 || block.RSIcaliber != 16) throw new Exception("defaults");

long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent recurrence with separate decimal average gains and losses.
static double[] Reference(double[] x, int n, double factor)
{
    var y = new double[x.Length];
    decimal up = 0, down = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (i != 0)
        {
            decimal d = (decimal)x[i] - (decimal)x[i - 1];
            decimal gain = Math.Max(0, d), loss = Math.Max(0, -d);
            if (i <= n)
            {
                up += gain / n;
                down += loss / n;
            }
            else
            {
                up = (up * (n - 1) + gain) / n;
                down = (down * (n - 1) + loss) / n;
            }
        }
        decimal rsi = down == 0 ? (up == 0 ? 50 : 100) : 100 - 100 / (1 + up / down);
        y[i] = i < n ? double.NaN : (double)((decimal)factor * (rsi - 50));
    }
    return y;
}

void Verify(double[] input, int n = 5, double factor = 16)
{
    var original = input.ToArray();
    block.RSIperiod = n;
    block.RSIcaliber = factor;
    var y = block.Execute(input);
    if (y.Count != input.Length || !input.SequenceEqual(original)) throw new Exception("input");
    var expected = Reference(input, n, factor);
    for (int i = 0; i < y.Count; i++)
    {
        Check(y[i], expected[i], 1e-8);
        if (Math.Abs(y[i]) > 50 * factor) throw new Exception("range");
    }
}
for (int length = 0; length < 10; length++) Verify(new double[length]);
Verify([2, 5, 1, 3, 2, 2, 4, 3, 3, 5, 1, 6, 6, 6, 4]);
Check(block.Execute([2, 5, 1, 3, 2, 2])[5], 0);
Check(block.Execute([1, 1e308, -1e308, 1, 0, 1])[5], 0);
foreach (double amplitude in new[] { double.Epsilon, 0.1, 1.0, 1e250, double.MaxValue })
{
    double[] extreme = [amplitude,-amplitude,amplitude,-amplitude,amplitude,-amplitude];
    Check(block.Execute(extreme)[5], -160, 1e-11);
    // In the old handler a rising MACD after a flat run returned zero.
    foreach (int sign in new[] { -1, 1 })
    {
        var step = new double[56];
        step[55] = amplitude * sign;
        var a = block.Execute(step);
        Check(a[54], 0);
        Check(a[55], sign * 800);
        Check(block.Execute(new ZeroLagMACD().Execute(step.Select(v => Math.Sign(v) * 1.0).ToArray()))[55], sign * 800);
    }
}
var pause = new double[30002];
pause[0] = -1;
pause[^1] = -double.Epsilon;
var held = block.Execute(pause);
Check(held[^2], 800);
Check(held[^1], -800);
var mixed = block.Execute([0,1,2,3,4,5,4,4,4,4]);
Check(mixed[5], 800);
Check(mixed[6], 480);
Check(mixed[9], 480);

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
var macd = new ZeroLagMACD().Execute(real).ToArray();
for (int n = 5; n <= 30; n++)
{
    for (int scale = 10; scale <= 50; scale++)
        Verify(macd, n, scale);
    Verify(real, n, 16.25);
    Verify(Enumerable.Repeat(18.3, 31).ToArray(), n);
    Verify(Enumerable.Range(0, 50).Select(i => (double)i).ToArray(), n);
    var baseline = block.Execute(macd);
    for (int m = 1; m < macd.Length; m++)
        Check(block.Execute(macd[..m])[^1], baseline[m - 1]);
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var full = block.Execute([..macd, gap, gap, ..macd]);
        Check(full[macd.Length], double.NaN);
        Check(full[macd.Length + 1], double.NaN);
        for (int i = 0; i < macd.Length; i++)
        {
            Check(full[i], baseline[i]);
            Check(full[i + macd.Length + 2], baseline[i]);
        }
    }
}
foreach (double c in new[]{double.NaN, double.NegativeInfinity, 9.0, 51.0})
{
    try { new CenteredWilderRSI { RSIcaliber = c }.Execute(real); throw new Exception("scale"); }
    catch (ArgumentOutOfRangeException) { }
}
foreach (int p in new[]{0, 4, 31})
{
    try { new CenteredWilderRSI { RSIperiod = p }.Execute(real); throw new Exception("period"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"CenteredWilderRSI OK: {checks} checks, {real.Length} BTCUSDT closes, 1066 grid combinations");
