using System.Text.Json;
using TSLabIndicators;

int checks = 0, real = 0;
var defaults = new LeaderMACD();
if ((defaults.FastEMA, defaults.SlowEMA, defaults.SignalEMA, defaults.Output) != (12, 26, 9, 0))
    throw new Exception("defaults");

double[] Run(double[] input, int f = 12, int s = 26, int p = 9, int mode = 0) =>
    new LeaderMACD { FastEMA = f, SlowEMA = s, SignalEMA = p, Output = mode }.Execute(input).ToArray();

void Check(double value, double expected, string label, double error = 0)
{
    checks++;
    if (expected.Equals(value) || double.IsFinite(value) && Math.Abs(value - expected) <= error) return;
    throw new Exception($"{label} got {value:R}, expected {expected:R}");
}

// The reference follows the definition directly, smoothing the price and
// then its deviation from each EMA. Neither of the two lag filters is used.
void Compare(double[] input, int f, int s, int p)
{
    var copy = input.ToArray();
    var line = Run(input, f, s, p);
    var bars = Run(input, f, s, p, 1);
    var events = Run(input, f, s, p, 2);
    if (!copy.SequenceEqual(input) || new[] { line, bars, events }.Any(x => x.Length != input.Length))
        throw new Exception("input or length");

    decimal Update(decimal previous, decimal x, int n) => previous + 2 * (x - previous) / (n + 1m);
    decimal a = 0, b = 0, u = 0, v = 0, signal = 0;
    bool reset = true;
    for (int i = 0; i < input.Length; i++)
    {
        if (!double.IsFinite(input[i]))
        {
            foreach (var series in new[] { line, bars, events }) Check(series[i], double.NaN, "gap");
            reset = true;
            continue;
        }
        decimal x = (decimal)input[i];
        if (reset)
        {
            a = b = x;
            u = v = signal = 0;
            reset = false;
        }
        a = Update(a, x, f);
        b = Update(b, x, s);
        u = Update(u, x - a, f);
        v = Update(v, x - b, s);
        decimal value = (a + u) - (b + v);
        decimal prior = signal;
        signal = Update(prior, value, p);
        Check(line[i], (double)value, "Leader", 1e-9);
        Check(bars[i], (double)(value - signal), "histogram", 1e-9);
        Check(events[i], prior < 0 && signal > 0 ? 1 : prior > 0 && signal < 0 ? -1 : 0, $"event {i} ({f},{s},{p})");
    }
}

foreach (var args1 in new[] { (0, 26, 9, 0), (12, -1, 9, 0), (12, 26, 0, 0), (12, 26, 9, 3) })
{
    try { Run([], args1.Item1, args1.Item2, args1.Item3, args1.Item4); throw new Exception("invalid"); }
    catch (ArgumentOutOfRangeException) { }
}
Compare([], 12, 26, 9);
Compare([1], 12, 26, 9);
Compare([2, 4], 12, 26, 9);
Compare([double.NaN, 1, 2, double.NaN, 2, 1, double.PositiveInfinity, double.NegativeInfinity, 4, 6], 3, 5, 3);
Compare(Enumerable.Repeat(0.1, 1000).ToArray(), 12, 26, 9);
var data = Enumerable.Range(0, 2048).Select(i => (double)((i * 73 + i * i * 19) % 797)).ToArray();
foreach (int f in Enumerable.Range(3, 18))
    foreach (int s in Enumerable.Range(3, 24))
        foreach (int p in Enumerable.Range(3, 18))
            Compare(data[..64], f, s, p);
foreach (var (f, s, p) in new[] { (1, 2, 1), (12, 26, 9), (20, 3, 20), (3, 20, 3), (9, 9, 1), (3, 5, int.MaxValue) })
    Compare(data, f, s, p);

for (int mode = 0; mode < 3; mode++)
{
    var full = Run(data, mode: mode);
    var shifted = Run(data.Select(x => 1e15 + x).ToArray(), mode: mode);
    var reverse = Run(data, 26, 12, 9, mode);
    var prefix = Run(data[..1250], mode: mode);
    var split = Run([1, 3, double.NaN, .. data], mode: mode);
    var ramp = Run(Enumerable.Range(0, 1440).Select(x => (double)x).ToArray(), mode: mode);
    for (int i = 0; i < data.Length; i++)
    {
        Check(shifted[i], full[i], "price offset");
        Check(reverse[i], -full[i], "swapped periods");
        Check(split[i + 3], full[i], "restart");
        if (i < prefix.Length) Check(prefix[i], full[i], "history");
        if (mode == 2 && i < ramp.Length) Check(ramp[i], 0, "false crossing");
    }
}
Check(Run([0, 1, 1], 1, 3, 1, 2)[2], 0, "touch");
Check(Run([0, 1, 1, 0], 1, 3, 1, 2)[3], 0, "leave zero");
Check(Run([0, 1, -1], 1, 3, 1, 2)[2], -1, "strict down");
Check(Run([0, -1, 1], 1, 3, 1, 2)[2], 1, "strict up");
// With these integer prices the third signal EMA is exactly zero.
// Moving that price a little to either side changes the crossing bar.
foreach (var (middle, crossAt) in new[] { (49998.0, -1), (49998.00000001, 3), (49997.99999999, 2) })
{
    double[] samples = [50000, 50003, middle, 49994];
    var signs = Run(samples, 3, 5, 20, 2);
    for (int i = 0; i < samples.Length; i++)
        Check(signs[i], i == crossAt ? -1 : 0, "zero boundary");
}
Check(Run([0, 3e-50, -4e-50], 3, 5, 20, 2)[2], -1, "tiny strict crossing");
var extreme = Enumerable.Range(0, 512).Select(i => i % 2 == 0 ? 1.0 : -1.0).ToArray();
var scaled = Run(extreme.Select(x => x * double.MaxValue).ToArray());
var normal = Run(extreme);
for (int i = 0; i < scaled.Length; i++)
    Check(scaled[i] / double.MaxValue, normal[i], "extreme", 2e-14);

foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    double[] prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
    foreach (var (f, s, p) in new[] { (12, 26, 9), (3, 3, 3), (3, 20, 20), (20, 3, 3), (20, 26, 20) })
        Compare(prices, f, s, p);
    real += prices.Length;
}
Console.WriteLine($"LeaderMACD passed {checks} values, real bars {real}.");
