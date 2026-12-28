using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected, string note, double eps = 2e-8)
{
    checks++;
    if (value.Equals(expected)) return;
    if (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > eps)
        throw new Exception($"{note}: got {value:R}, expected {expected:R}");
}

IList<double> Run(double[] prices, int fast = 23, int slow = 50, int cd = 1, int n = 10)
{
    var block = new ShaffTrend { FastMAPeriod = fast, SlowMAPeriod = slow, CDPeriod = cd, STCPeriod = n };
    var result = block.Execute(prices);
    Check(result.Count, prices.Length, "length");
    return result;
}

// Independent reference: absolute EMA levels, full intermediate series,
// decimal arithmetic and chronological windows rather than circular buffers.
decimal[] Ema(decimal[] input, int period)
{
    var y = new decimal[input.Length];
    for (int i = 0; i < input.Length; i++)
        y[i] = i == 0 ? input[i] : ((period - 1) * y[i - 1] + 2 * input[i]) / (period + 1);
    return y;
}

decimal[] Rank(decimal[] input, int n)
{
    var points = new decimal[input.Length];
    for (int i = 0; i < input.Length; i++)
    {
        decimal low = input[i], high = input[i];
        for (int k = Math.Max(0, i - n + 1); k < i; ++k)
        {
            low = Math.Min(low, input[k]);
            high = Math.Max(high, input[k]);
        }
        points[i] = high > low ? 100 * (input[i] - low) / (high - low)
            : i > 0 ? points[i - 1] : 0;
    }
    return Ema(points, 3);
}

void Compare(double[] v, int f = 23, int s = 50, int cd = 1, int n = 10)
{
    var result = Run(v, f, s, cd, n);
    var x = Array.ConvertAll(v, p => (decimal)p);
    var spread = Ema(x, f).Zip(Ema(x, s), (a, b) => a - b).ToArray();
    var expected = Rank(Rank(Ema(spread, cd), n), n);
    for (int i = 0; i < v.Length; ++i)
    {
        Check(result[i], (double)expected[i], $"{f}/{s}/{cd}/{n} bar {i}");
        if (!(result[i] >= 0 && result[i] <= 100)) throw new Exception("range");
    }
}

var instance = new ShaffTrend();
Check(instance.FastMAPeriod, 23, "fast");
Check(instance.SlowMAPeriod, 50, "slow");
Check(instance.CDPeriod, 1, "smoothing");
Check(instance.STCPeriod, 10, "cycle");
Check(instance.Execute([]).Count, 0, "empty");
try { instance.Execute(null!); throw new Exception("expected null rejection"); }
catch (ArgumentNullException) { }
var random = new Random(189);
var input = Enumerable.Range(0, 900).Select(i => 100 + random.Next(-70, 71) / 8d).ToArray();
var untouched = input.ToArray();
var full = Run(input);
for (int i = 1; i <= 105; i++)
{
    Compare(input[..i]);
    if (!Run(input[..i]).SequenceEqual(full.Take(i))) throw new Exception("prefix changed");
}
foreach (int f in new[] {5, 23, 50, 100})
    foreach (int s in new[] {20, 50, 200})
        foreach (int cd in new[] {1, 7, 25})
            foreach (int n in new[] {5, 10, 30}) Compare(input, f, s, cd, n);

var flat = Enumerable.Repeat(100d, 550).ToArray();
Compare(flat);
var pulse = flat.ToArray();
pulse[5] = 101;
Compare(pulse);
Check(Run(pulse)[50], 99.97558593792407, "early impulse");
pulse[5] = 99;
Compare(pulse);
Check(Run([10, 11, 12])[2], 75, "immediate rise");
Check(Run([10, 9, 8])[2], 0, "immediate fall");
var extremes = Run([double.MaxValue, -double.MaxValue, double.MaxValue, 0]);
var pattern = Run([1, -1, 1, 0]);
for (int i = 0; i < pattern.Count; i++) Check(extremes[i], pattern[i], "extremes");
var shifted = Run(input.Select(x => 1e14 + x).ToArray());
var scaled = Run(input.Select(x => 1e-12 * x).ToArray());
var bounded = Run(input, -1, 1000, 0, 99);
var limit = Run(input, 5, 200, 1, 30);
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var split = Run([.. input[..80], gap, .. input]);
    Check(split[80], double.NaN, "gap");
    for (int i = 0; i < input.Length; i++)
    {
        Check(split[81 + i], full[i], "restart", 0);
        Check(bounded[i], limit[i], "clamp", 0);
        Check(shifted[i], full[i], "offset");
        Check(scaled[i], full[i], "scale");
    }
}
if (!untouched.SequenceEqual(input)) throw new Exception("input changed");
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = data.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    foreach (int f in new[] {5, 23, 100})
        foreach (int s in new[] {20, 50, 200})
            foreach (int cd in new[] {1, 7, 25})
                foreach (int n in new[] {5, 10, 30}) Compare(prices, f, s, cd, n);
}
Console.WriteLine($"Schaff Trend Cycle: {checks} checks passed.");
