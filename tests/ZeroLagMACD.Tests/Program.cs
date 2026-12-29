using TSLabIndicators;

var block = new ZeroLagMACD();
if ((block.FP, block.SP, block.SignalP, block.SignalLine) != (12, 26, 9, false))
    throw new Exception("defaults");

int count = 0;
void Check(double value, double target, double tolerance = 1e-10)
{
    if (double.IsNaN(target) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(target - value) > tolerance)
        throw new Exception($"bar check {count}: {value:R} vs {target:R}");
    count++;
}

// Direct definition in decimal, independent of the second-difference recursion.
static decimal[] Dema(decimal[] source, int period)
{
    if (source.Length == 0) return [];
    var result = new decimal[source.Length];
    decimal a = source[0], b = a;
    for (int i = 0; i < source.Length; i++)
    {
        a += 2 * (source[i] - a) / (period + 1M);
        b += 2 * (a - b) / (period + 1M);
        result[i] = 2 * a - b;
    }
    return result;
}

void Verify(double[] input, int fast, int slow, int signal, double eps = 1e-10)
{
    var backup = input.ToArray();
    var prices = Array.ConvertAll(input, x => (decimal)x);
    var first = Dema(prices, fast);
    var second = Dema(prices, slow);
    var line = first.Zip(second, (a, b) => a - b).ToArray();
    var ma = Dema(line, signal);
    foreach (bool mode in new[] { false, true })
    {
        var h = new ZeroLagMACD { FP = fast, SP = slow, SignalP = signal, SignalLine = mode };
        var y = h.Execute(input);
        if (y.Count != input.Length || !input.SequenceEqual(backup)) throw new Exception("shape");
        for (int i = 0; i < input.Length; i++)
        {
            double expected = (double)(mode ? ma[i] : line[i]);
            Check(y[i], expected, eps);
            if (Math.Abs(expected) > eps && Math.Sign(y[i]) != Math.Sign(expected))
                throw new Exception("sign");
        }
    }
}

Verify([], 12, 26, 9);
Verify([1], 12, 26, 9);
Verify([31, 29, 33, 38, 21, 21, 23], 3, 5, 2);
Verify(Enumerable.Repeat(0.1, 1500).ToArray(), 12, 26, 9);
Verify(Enumerable.Range(0, 500).Select(i => i == 31 ? 100.0 : 0).ToArray(), 12, 26, 9);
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
var random = new Random(217);
var data = Enumerable.Range(0, 350).Select(i => random.Next(-9000, 9000) / 8.0).ToArray();
foreach (int p in new[] { 1, 5, 12, 26, 50, 100, 200 })
foreach (int q in new[] { 1, 5, 12, 26, 50, 100, 200 })
foreach (int n in new[] { 1, 5, 9, 50 })
{
    Verify(real, p, q, n);
    Verify(data, p, q, n);
}

// A ramp has a closed form for the residual x - DEMA(x) with x[0] = 0.
// Direct subtraction of two rounded prices used to lose the sign after bar 447.
double[] ramp = Enumerable.Range(0, 1440).Select(i => (double)i).ToArray();
var rampLine = block.Execute(ramp);
static double Lag(int i, int n) => i * Math.Pow((n - 1.0) / (n + 1.0), i + 1);
for (int i = 1; i < ramp.Length; i++)
{
    double expected = Lag(i, 26) - Lag(i, 12);
    Check(rampLine[i], expected, expected * 2e-12);
}
if (rampLine[448] <= 0 || rampLine[518] <= 0) throw new Exception("false crossover");
var small = Enumerable.Range(0, 1440).Select(i => (double)(i % 17)).ToArray();
var offset = small.Select(x => 1e14 + x).ToArray();
foreach (bool signal in new[] { false, true })
{
    block.SignalLine = signal;
    var y = block.Execute(small);
    var z = block.Execute(offset);
    for (int i = 0; i < y.Count; i++) Check(y[i], z[i], 0);
    var baseLine = block.Execute(real);
    var longSeries = real.Concat(new[] { double.NaN, double.NegativeInfinity })
        .Concat(real).Append(double.PositiveInfinity).Concat(real).ToArray();
    var output = block.Execute(longSeries);
    for (int j = 0; j < real.Length; j++)
    {
        Check(output[j], baseLine[j], 0);
        Check(output[real.Length + 2 + j], baseLine[j], 0);
        Check(output[2 * real.Length + 3 + j], baseLine[j], 0);
    }
    foreach (var j in new[] { real.Length, real.Length + 1, 2 * real.Length + 2 })
        Check(output[j], double.NaN);
    for (int n = 1; n <= real.Length; n++)
    {
        var prefix = block.Execute(real[..n]);
        for (int i = 0; i < n; i++) Check(prefix[i], baseLine[i], 0);
    }
    var large = block.Execute([double.MaxValue, double.MaxValue / 2, double.MaxValue, -double.MaxValue]);
    if (large.Any(v => !double.IsFinite(v))) throw new Exception("intermediate overflow");
}
foreach (var h in new[] { new ZeroLagMACD { FP = 0 }, new ZeroLagMACD { SP = -1 },
                           new ZeroLagMACD { SignalP = 0 } })
{
    try { h.Execute(real); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"ZeroLagMACD OK: {count} values, {real.Length} BTCUSDT closes, 196 period combinations, both lines");
