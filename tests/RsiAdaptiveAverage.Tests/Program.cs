using TSLabIndicators;

var block = new RsiAdaptiveAverage();
if (block.RSIperiod != 14) throw new Exception("default period");
long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent reference: two EMAs in decimal, then RSI and its distance from 50.
static double[] Reference(double[] x, int n)
{
    var y = new double[x.Length];
    decimal up = 0, down = 0, average = 0;
    for (int i = 0; i < x.Length; i++)
    {
        decimal price = (decimal)x[i];
        decimal change = i == 0 ? 0 : price - (decimal)x[i - 1];
        up = ((n - 1) * up + 2 * Math.Max(0, change)) / (n + 1);
        down = ((n - 1) * down + 2 * Math.Max(0, -change)) / (n + 1);
        decimal rsi = down + up == 0 ? 50 : 100 * up / (up + down);
        decimal weight = Math.Abs(rsi - 50) / 50;
        average = i <= n ? price : weight * price + (1 - weight) * average;
        y[i] = (double)average;
    }
    return y;
}

void Verify(double[] input, int n)
{
    block.RSIperiod = n;
    var copy = input.ToArray();
    var expected = Reference(input, n);
    var actual = block.Execute(input);
    if (actual.Count != expected.Length || !input.SequenceEqual(copy)) throw new Exception("input or length");
    for (int i = 0; i < input.Length; i++)
    {
        if (i <= n) Check(actual[i], input[i]);
        else
        {
            Check(actual[i], expected[i], 3e-12 * Math.Max(1, Math.Abs(expected[i])));
            if (actual[i] < Math.Min(actual[i - 1], input[i]) || actual[i] > Math.Max(actual[i - 1], input[i]))
                throw new Exception("overshoot");
        }
    }
}

// At RSI 50 the line holds its previous level, even well past the warm-up.
block.RSIperiod = 3;
double[] late = [..Enumerable.Repeat(10.0, 500), 12, ..Enumerable.Repeat(11.0, 11)];
var frozen = block.Execute(late);
for (int i = 500; i < late.Length; i++) Check(frozen[i], 12);
Verify([0,0,0,0,2,1,1,1,0,2], 3);
var plateau = block.Execute([0,0,3, ..Enumerable.Repeat(2.0, 998)]);
for (int i = 3; i < plateau.Count; i++) Check(plateau[i], 2);
Check(block.Execute([0,0,0,0,2,1,1,1,0])[8], 0.4, 1e-15);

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
var random = new Random(220);
double[] noise = Enumerable.Range(0, 1440).Select(_ => random.Next(-2000,2000) / 8.0).ToArray();
for (int n = 2; n <= 30; n++)
{
    Verify(real, n);
    Verify(noise, n);
    Verify(Enumerable.Repeat(18.3, 250).ToArray(), n);
    Verify(Enumerable.Range(0, 128).Select(i => (double)i).ToArray(), n);
    Verify(Enumerable.Range(0, 128).Select(i => -(double)i).ToArray(), n);
    Verify(Enumerable.Range(0, 128).Select(i => i == 80 ? 99.0 : 0).ToArray(), n);
    Verify(Enumerable.Range(0, 512).Select(i => (double)(i % 2)).ToArray(), n);
    Check(block.Execute([]).Count, 0);
    var baseline = block.Execute(real);
    for (int m = 1; m < real.Length; m++) Check(block.Execute(real[..m])[^1], baseline[m - 1]);
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var full = block.Execute([..real, gap, gap, ..real]);
        Check(full[real.Length], double.NaN);
        Check(full[real.Length + 1], double.NaN);
        for (int i = 0; i < real.Length; i++)
        {
            Check(full[i], baseline[i]);
            Check(full[i + real.Length + 2], baseline[i]);
        }
    }
    foreach (int power in new[] { 1010, -1050 })
    {
        var scaled = block.Execute(noise.Select(x => Math.ScaleB(x, power)).ToArray());
        var normal = block.Execute(noise);
        for (int i = 0; i < noise.Length; i++)
            Check(Math.ScaleB(scaled[i], -power), normal[i], power < 0 ? 3e-6 : 1e-11);
    }
    double max = double.MaxValue;
    foreach (var v in block.Execute([..Enumerable.Repeat(max, n + 1), -max, max, -max, 0]))
        if (!double.IsFinite(v)) throw new Exception("overflow");
}
block.RSIperiod = 3;
var after = block.Execute([0,0,0,0,2,1, ..Enumerable.Repeat(1.0, 5000), 0.0, double.Epsilon]);
Check(after[^3], 2);
Check(after[^2], 0);
Check(after[^1], double.Epsilon);
foreach (int p in new[] { 0, 1, 31 })
{
    try { new RsiAdaptiveAverage { RSIperiod = p }.Execute(real); throw new Exception("period"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"RsiAdaptiveAverage OK: {checks} checks, {real.Length} BTCUSDT closes, periods 2..30");
