using TSLabIndicators;

var block = new DynamicZoneRSI();
if (block.rsiPeriod != 13 || block.T3period != 3 || block.T3Hot != 0.618 ||
    block.BandsPeriod != 18 || block.BandsShift != 1.3185 || block.EmaPeriod != 5 ||
    block.Output != 0) throw new Exception("defaults");

long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent reference: separate gain and loss EMAs, three generalized
// double EMAs in decimal and a direct, centered sample variance.
static double[][] Reference(double[] prices, DynamicZoneRSI p)
{
    var output = Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(double.NaN, prices.Length).ToArray()).ToArray();
    decimal a = 2m / (p.rsiPeriod + 1), b = 4m / (p.T3period + 3);
    decimal v = (decimal)p.T3Hot, k = (decimal)p.BandsShift;
    decimal[] first = new decimal[3], second = new decimal[3];
    decimal up = 0, down = 0, rsi = 50, ema = 0, prev = 0;
    var window = new Queue<decimal>();
    bool seed = true;
    for (int i = 0; i < prices.Length; i++)
    {
        if (!double.IsFinite(prices[i])) { seed = true; continue; }
        decimal x = (decimal)prices[i];
        if (seed)
        {
            up = down = 0;
            rsi = 50;
            window.Clear();
            prev = x;
        }
        decimal delta = x - prev;
        prev = x;
        up += a * (Math.Max(0, delta) - up);
        down += a * (Math.Max(0, -delta) - down);
        if (delta != 0) rsi = 100 * up / (up + down);
        decimal value = rsi;
        for (int j = 0; j < 3; j++)
        {
            first[j] = seed ? value : b * value + (1 - b) * first[j];
            second[j] = seed ? value : b * first[j] + (1 - b) * second[j];
            value = (1 + v) * first[j] - v * second[j];
        }
        output[0][i] = (double)value;
        ema = seed ? value : ema + 2 * (value - ema) / (p.EmaPeriod + 1);
        output[4][i] = (double)ema;
        seed = false;
        window.Enqueue(value);
        if (window.Count > p.BandsPeriod) window.Dequeue();
        if (window.Count < p.BandsPeriod) continue;
        decimal center = window.Average();
        var variance = window.Sum(y => (y - center) * (y - center)) / (window.Count - 1);
        double width = (double)k * Math.Sqrt((double)variance);
        output[1][i] = (double)center + width;
        output[2][i] = (double)center - width;
        output[3][i] = (double)center;
    }
    return output;
}

void Compare(double[] prices, DynamicZoneRSI p, bool prefixes = false)
{
    var expected = Reference(prices, p);
    for (int mode = 0; mode < 5; mode++)
    {
        p.Output = mode;
        var actual = p.Execute(prices);
        Check(actual.Count, prices.Length);
        for (int i = 0; i < prices.Length; i++) Check(actual[i], expected[mode][i], 1e-8);
        if (!prefixes) continue;
        foreach (int n in new[] { 0, 1, p.rsiPeriod, p.BandsPeriod - 1, p.BandsPeriod, p.BandsPeriod + 1, 50, 130 })
        {
            var early = p.Execute(prices[..n]);
            Check(early.Count, n);
            for (int j = 0; j < n; j++) Check(early[j], actual[j]);
        }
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
var random = new Random(222);
double[] noise = Enumerable.Range(0, 1000).Select(i => (double)random.Next(-200, 201)).ToArray();
double[] uptrend = Enumerable.Range(0, 720).Select(i => (double)i).ToArray();
double[] flat = Enumerable.Repeat(50.0, 720).ToArray();
double[] spikes = Enumerable.Range(0, 720).Select(i => i == 130 ? 51.0 : 50.0).ToArray();
double[] equal = [..Enumerable.Repeat(10.0, 500), 13, ..Enumerable.Repeat(11.0, 5200), 12];
double[] gaps = [..real, double.NaN, ..real.Take(17), double.NegativeInfinity, double.PositiveInfinity, ..real];
Compare(real, block, true);
Compare(noise, block);
Compare(gaps, block);
Compare(spikes, block);
Compare(uptrend, block);
Compare(uptrend.Select(x => -x).ToArray(), block);
Compare(equal, new() { rsiPeriod = 5, T3period = 1, T3Hot = 1, BandsPeriod = 8, BandsShift = 1, EmaPeriod = 1 });
Compare(real, new() { rsiPeriod = 5, T3period = 1, T3Hot = 0.1, BandsPeriod = 8, BandsShift = 1, EmaPeriod = 1 }, true);
Compare(real, new() { rsiPeriod = 30, T3period = 8, T3Hot = 1, BandsPeriod = 25, BandsShift = 3, EmaPeriod = 25 }, true);
for (int n = 5; n <= 30; n++) Compare(real, new() { rsiPeriod = n });
for (int n = 1; n <= 8; n++) Compare(real, new() { T3period = n });
for (int n = 1; n <= 25; n++) Compare(real, new() { EmaPeriod = n });
for (int n = 0; n <= 18; n++) Compare(real, new() { T3Hot = (10 + 5 * n) / 100.0 });
for (int n = 0; n <= 20; n++) Compare(real, new() { BandsShift = (10 + n) / 10.0 });
for (int n = 8; n <= 25; n++)
{
    Compare(real, new() { BandsPeriod = n });
    for (int mode = 0; mode < 5; mode++)
    {
        var p = new DynamicZoneRSI { BandsPeriod = n, Output = mode };
        var y = p.Execute(flat);
        for (int i = 0; i < y.Count; i++)
            Check(y[i], mode is >= 1 and <= 3 && i < n - 1 ? double.NaN : 50);
        foreach (var value in p.Execute(uptrend).Skip(n - 1))
            if (!double.IsFinite(value)) throw new Exception("band disappeared");
    }
}
var balanced = new DynamicZoneRSI { rsiPeriod = 5, T3period = 1 }.Execute(equal);
for (int i = 501; i < equal.Length - 1; i++) Check(balanced[i], 50);
Check(balanced[^1], 100);
for (int mode = 0; mode < 5; mode++)
{
    var p = new DynamicZoneRSI { Output = mode };
    var day = p.Execute(real);
    var restored = p.Execute(gaps);
    for (int i = 0; i < real.Length; i++) Check(restored[gaps.Length - real.Length + i], day[i]);
    p.BandsShift = 1.3185 + 0.1 - 0.1;
    p.T3Hot = 0.618 - 0.05 + 0.05;
    var backwards = p.Execute(real);
    for (int i = 0; i < day.Count; i++) Check(backwards[i], day[i]);
    var pattern = Enumerable.Range(0, 400).Select(i => (double)(i % 3 - 1)).ToArray();
    var normal = p.Execute(pattern);
    foreach (double scale in new[] { double.Epsilon, double.MaxValue })
    {
        var extreme = p.Execute(pattern.Select(v => v * scale).ToArray());
        for (int i = 0; i < normal.Count; i++) Check(extreme[i], normal[i], 1e-9);
    }
}
foreach (var bad in new DynamicZoneRSI[] {
    new() { rsiPeriod = 4 }, new() { rsiPeriod = 31 }, new() { T3period = 0 }, new() { T3period = 9 },
    new() { T3Hot = double.NaN }, new() { T3Hot = 1.1 }, new() { T3Hot = 0 },
    new() { BandsPeriod = 7 }, new() { BandsPeriod = 26 }, new() { BandsShift = double.PositiveInfinity },
    new() { BandsShift = 0.9 }, new() { BandsShift = 3.1 }, new() { EmaPeriod = 0 }, new() { EmaPeriod = 26 },
    new() { Output = -1 }, new() { Output = 5 } })
{
    try { bad.Execute(real); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"DynamicZoneRSI OK: {checks} checks, {real.Length} BTCUSDT closes, all five outputs");
