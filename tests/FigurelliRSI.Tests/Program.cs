using TSLabIndicators;

var block = new FigurelliRSI();
if (block.Period != 120 || block.Gain != 0 || block.preSmooth != 0 || block.postSmooth != 0)
    throw new Exception("defaults");

long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent reference: sum the actual moves in the first window, then
// update separate average gains and losses using Wilder's recurrence.
static double[] Reference(double[] prices, FigurelliRSI p)
{
    var output = new double[prices.Length];
    var input = new Queue<decimal>();
    var line = new Queue<decimal>();
    int n = p.Period, count = 0;
    decimal up = 0, down = 0, previous = 0;
    decimal initial = p.Gain < 1 ? n / 5 : (decimal)p.Gain, gain = initial;
    for (int i = 0; i < prices.Length; i++)
    {
        output[i] = double.NaN;
        if (!double.IsFinite(prices[i]))
        {
            input.Clear();
            line.Clear();
            count = 0;
            up = down = 0;
            gain = initial;
            continue;
        }
        input.Enqueue((decimal)prices[i]);
        if (input.Count > Math.Max(p.preSmooth, 1)) input.Dequeue();
        decimal price = input.Average();
        var dx = price - previous;
        previous = price;
        if (count++ == 0) continue;
        decimal positive = Math.Max(0, dx), negative = Math.Max(0, -dx);
        if (count <= n + 1)
        {
            up += positive;
            down += negative;
            if (count <= n) continue;
            up /= n;
            down /= n;
        }
        else
        {
            up = ((n - 1) * up + positive) / n;
            down = ((n - 1) * down + negative) / n;
        }
        decimal rsi = up + down == 0 ? 50 : 100 * up / (up + down);
        decimal value = 50 + gain * (rsi - 50);
        line.Enqueue(Math.Clamp(value, 0, 100));
        if (value < 0 || value > 100) gain = Math.Max(1, gain - 0.1m);
        if (line.Count > Math.Max(p.postSmooth, 1)) line.Dequeue();
        output[i] = (double)line.Average();
    }
    return output;
}
void Verify(double[] input, FigurelliRSI p)
{
    var expected = Reference(input, p);
    var actual = p.Execute(input);
    Check(actual.Count, input.Length);
    for (int i = 0; i < actual.Count; i++)
    {
        Check(actual[i], expected[i], 5e-8);
        if (actual[i] is < 0 or > 100) throw new Exception("range");
    }
}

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
var random = new Random(223);
var data = Enumerable.Range(0, 1660).Select(i => 100 + random.NextDouble() * 8 + Math.Sin(i * 0.07)).ToArray();
foreach (int n in new[] { 0, 1, 2, 10, 11, 119, 120, 121, 122, 131 })
    Verify(real.Take(n).ToArray(), block);
foreach (int n in Enumerable.Range(1, 30).Select(i => i * 10).Concat(new[] { 11, 119, 121, 257, 299 }))
{
    foreach (double g in new[] { 0, 1, 10, 0.75, 4.5 })
    {
        var p = new FigurelliRSI { Period = n, Gain = g };
        Verify(data, p);
        Verify(real, p);
        p.preSmooth = 20;
        p.postSmooth = 10;
        Verify(data, p);
    }
}
foreach (int s in Enumerable.Range(0, 21))
{
    var p = new FigurelliRSI { Period = 30, preSmooth = s, postSmooth = 20 - s };
    Verify(data, p);
    Verify(real, p);
}
foreach (double g in Enumerable.Range(0, 11)) Verify(data, new FigurelliRSI { Gain = g });
var gap = data.ToArray();
gap[0] = gap[122] = gap[123] = double.NaN;
gap[620] = double.PositiveInfinity;
gap[1321] = double.NegativeInfinity;
foreach (int s in new[] { 0, 1, 10, 20 })
{
    var p = new FigurelliRSI { preSmooth = s, postSmooth = s };
    Verify(gap, p);
    Verify(Enumerable.Range(0, 460).Select(i => i == 130 ? 51.0 : 50.0).ToArray(), p);
    foreach (int dir in new[] { -1, 0, 1 })
    {
        var prices = Enumerable.Range(0, 1400).Select(i => (double)i * dir).ToArray();
        var output = p.Execute(prices);
        for (int i = 0; i < output.Count; i++) Check(output[i], i < 120 ? double.NaN : 50 + 50 * dir);
    }
    var whole = p.Execute(gap);
    var tail = p.Execute(gap[124..620]);
    for (int i = 0; i < tail.Count; i++) Check(tail[i], whole[i + 124]);
    foreach (int n in new[] { 1, 120, 121, 123, 245, 300, 619, 621, 1143, 1659 })
    {
        var shorter = p.Execute(gap[..n]);
        for (int i = 0; i < n; i++) Check(shorter[i], whole[i]);
    }
}
var unit = new FigurelliRSI { Period = 10, Gain = 1 };
Check(unit.Execute([110,101,102,103,104,105,106,107,108,109,110])[10], 50);
Check(unit.Execute([0,0,0,0,0,0,0,0,0,0,1])[10], 100);
Check(unit.Execute([1,0,0,0,0,0,0,0,0,0,0])[10], 0);
foreach (int n in Enumerable.Range(10, 21))
{
    var a = new CenteredWilderRSI { RSIperiod = n, RSIcaliber = 10 }.Execute(data);
    var b = new FigurelliRSI { Period = n, Gain = 1 }.Execute(data);
    for (int i = 0; i < b.Count; i++) Check(b[i], 50 + a[i] / 10, 3e-14);
}
// Exactly +/- 50 is not a clip. A real overshoot reduces gain only on
// the following bar. Test both directions, plus automatic gain at N=10.
foreach (int sign in new[] { 1, -1 })
foreach (double g in new[] { 0, 2 })
foreach (double peak in new[] { 3, 3.00001, 2.99999, 4 })
{
    double[] path = [0, peak, peak - 1, peak - 1, peak - 1, peak - 1, peak - 1,
                     peak - 1, peak - 1, peak - 1, peak - 1, peak - 2];
    Verify(path.Select(v => sign * v).ToArray(), new FigurelliRSI { Period = 10, Gain = g });
}
// With +79 then -59 the ratio is 10/69. A gain of 7 drops to 6.9
// once and must stay there. The lower limit must be exactly zero.
foreach (int sign in new[] { -1, 1 })
foreach (var (peak, end, gain) in new[] { (79, 20, 7), (2, 1, 3), (6, 2, 5) })
{
    var src = Enumerable.Range(0, 20).Select(i => sign * (double)(i == 0 ? 0 : i == 1 ? peak : end)).ToArray();
    var values = new FigurelliRSI { Period = 10, Gain = gain }.Execute(src);
    for (int i = 10; i < values.Count; i++) Check(values[i], sign == 1 ? 100 : 0);
}
var example = Enumerable.Range(0, 700).Select(i => (double)(i % 3 - 1)).ToArray();
var normal = block.Execute(example);
foreach (double scale in new[] { double.Epsilon, double.MaxValue })
{
    var test = block.Execute(example.Select(x => x * scale).ToArray());
    for (int i = 0; i < test.Count; i++) Check(test[i], normal[i], 1e-10);
}
var flat = new FigurelliRSI { preSmooth = 20, Period = 10 };
Check(flat.Execute(Enumerable.Repeat(double.MaxValue, 32).ToArray())[^1], 50);
foreach (var p in new FigurelliRSI[] {
    new() { Period = 9 }, new() { Period = 301 }, new() { Gain = double.NaN },
    new() { Gain = double.PositiveInfinity }, new() { Gain = 10.1 }, new() { Gain = -1 },
    new() { preSmooth = -1 }, new() { preSmooth = 21 }, new() { postSmooth = -1 }, new() { postSmooth = 21 } })
{
    try { p.Execute(real); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"FigurelliRSI OK: {checks} checks, {real.Length} BTCUSDT closes");
