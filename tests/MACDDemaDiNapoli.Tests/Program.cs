using System.Text.Json;
using TSLabIndicators;

int checks = 0, real = 0;
var defaults = new MACDDemaDiNapoli();
if ((defaults.FastEMA, defaults.SlowEMA, defaults.SignalEMA, defaults.Output) != (8.3896, 17.5185, 9.0503, 0))
    throw new Exception("defaults");

double[] Run(double[] input, double f = 8.3896, double s = 17.5185, double p = 9.0503, int mode = 0) =>
    new MACDDemaDiNapoli { FastEMA = f, SlowEMA = s, SignalEMA = p, Output = mode }.Execute(input).ToArray();

void Check(double value, double expected, string label, double error = 0)
{
    checks++;
    if (expected.Equals(value) || double.IsFinite(value) && Math.Abs(value - expected) <= error) return;
    throw new Exception($"{label} got {value:R}, expected {expected:R}");
}

// Independent decimal reference using the two price averages directly.
void Compare(double[] input, double f, double s, double p)
{
    var copy = input.ToArray();
    var lines = Enumerable.Range(0, 5).Select(k => Run(input, f, s, p, k)).ToArray();
    if (!copy.SequenceEqual(input) || lines.Any(x => x.Length != input.Length))
        throw new Exception("input or length");

    decimal Next(decimal prior, decimal x, double n) => prior + 2 * (x - prior) / ((decimal)n + 1);
    decimal a = 0, b = 0, signal = 0;
    bool reset = true;
    for (int i = 0; i < input.Length; i++)
    {
        if (!double.IsFinite(input[i]))
        {
            foreach (var series in lines) Check(series[i], double.NaN, "gap");
            reset = true;
            continue;
        }
        decimal x = (decimal)input[i];
        if (reset)
        {
            a = b = x;
            signal = 0;
            reset = false;
        }
        a = Next(a, x, f);
        b = Next(b, x, s);
        decimal value = a - b;
        signal = Next(signal, value, p);
        Check(lines[0][i], (double)value, "MACD", 1e-9);
        Check(lines[1][i], (double)signal, "signal", 1e-9);
        Check(lines[2][i], (double)a, "fast", 1e-9);
        Check(lines[3][i], (double)b, "slow", 1e-9);
        Check(lines[4][i], Math.Sign(value - signal), $"sign {i} ({f},{s},{p})");
    }
}

foreach (var (f, s, p, k) in new[] { (0d, 2d, 1d, 0), (1, double.NaN, 1, 0), (1, 9, double.PositiveInfinity, 0), (3, 5, 0.99, 0), (1, 1, 1, -1), (2, 2, 2, 5) })
{
    try { Run([], f, s, p, k); throw new Exception("invalid"); }
    catch (ArgumentOutOfRangeException) { }
}
Compare([], 1, 1, 1);
Compare([1], 3, 20, 3);
Compare([double.NaN, 1, 2, double.NaN, 2, 1, double.PositiveInfinity, double.NegativeInfinity, 4, 6], 3, 5, 3);
Compare(Enumerable.Repeat(50_000d, 2048).ToArray(), 8.3896, 17.5185, 9.0503);
Compare([0, 1, 1, 2, 3, 2, 1, 0], 1, 3, 3);
var rand = new Random(212);
var data = Enumerable.Range(0, 64).Select(i => (double)rand.Next(50000, 50100)).ToArray();
for (int f = 3; f <= 20; f++)
    for (int s = 3; s <= 20; s++)
        for (int p = 3; p <= 20; p++)
            Compare(data, f, s, p);
Compare(data, 1, 2, 1);
Compare(data, 8.3896, 8.3897, 1.0001);
Compare(data, 8.3896, 17.5185, 9.0503);
for (int k = 0; k < 5; k++)
{
    var expected = Run(data, mode: k);
    if (!Run(data[..45], mode: k).SequenceEqual(expected[..45])) throw new Exception("prefix");
    if (!Run(data, 8.3896 + 2e-15, 17.5185, 9.0503, k).SequenceEqual(expected)) throw new Exception("step");
    if (k is 2 or 3) continue;
    if (!Run(data.Select(x => x + 1e12).ToArray(), mode: k).SequenceEqual(expected)) throw new Exception("offset");
    var swapped = Run(data, 17.5185, 8.3896, 9.0503, k);
    for (int i = 0; i < expected.Length; i++) Check(swapped[i], -expected[i], "swap");
}
var ramp = Run(Enumerable.Range(0, 2048).Select(i => (double)i).ToArray(), mode: 4);
var step = Run(Enumerable.Range(0, 2048).Select(i => i == 0 ? 0d : 1d).ToArray(), mode: 4);
for (int i = 1; i < ramp.Length; i++)
{
    Check(ramp[i], 1, "slope");
    if (i > 30) Check(step[i], -1, "step");
}
Check(Run([0, 1, 1], 1, 3, 3, 4)[2], 0, "touch");
Check(Run([0, 1, 1 + 1e-11], 1, 3, 3, 4)[2], 1, "near touch");
Check(Run([0, 1e-100, 1e-100 - 1e-111], 1, 3, 3, 4)[2], -1, "tiny");
var extreme = Enumerable.Range(0, 512).Select(i => i % 2 == 0 ? 1.0 : -1.0).ToArray();
var scaled = Run(extreme.Select(x => x * double.MaxValue).ToArray());
var normal = Run(extreme);
for (int i = 0; i < scaled.Length; i++)
    Check(scaled[i] / double.MaxValue, normal[i], "extreme", 2e-14);

foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    double[] prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
    foreach (var (f, s, p) in new[] { (8.3896, 17.5185, 9.0503), (3, 3, 3), (3, 20, 20), (20, 3, 3), (1, 20, 1) })
        Compare(prices, f, s, p);
    real += prices.Length;
}
Console.WriteLine($"MACDDemaDiNapoli passed {checks} values, real bars {real}.");
