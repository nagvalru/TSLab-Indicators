using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected, string note, double eps = 2e-10)
{
    checks++;
    if (value.Equals(expected)) return;
    if (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > eps)
        throw new Exception($"{note}: got {value:R}, expected {expected:R}");
}

IList<double> Run(double[] prices, int n = 14, int m = 8, int mode = 0)
{
    var block = new SGMAR { RSIPeriod = n, MAPeriod = m, Output = mode };
    var result = block.Execute(prices);
    Check(result.Count, prices.Length, "length");
    return result;
}

// Independent decimal recurrence for the two exponential means. For the
// simple average, read each window directly in chronological order.
void Compare(double[] v, int n, int m)
{
    var simple = Run(v, n, m);
    var exponential = Run(v, n, m, 1);
    var spread = Run(v, n, m, 2);
    var points = new decimal[v.Length];
    decimal up = 0, down = 0, ema = 50;
    for (int i = 0; i < v.Length; i++)
    {
        if (i > 0)
        {
            decimal dx = (decimal)v[i] - (decimal)v[i-1];
            up += 2 * (Math.Max(0, dx) - up) / (n + 1);
            down += 2 * (Math.Max(0, -dx) - down) / (n + 1);
        }
        points[i] = up + down == 0 ? 50 : 100 * up / (up + down);
        ema = (ema * (m - 1) + points[i] * 2) / (m + 1);
        decimal total = 0;
        for (int j = Math.Max(0, i - m + 1); j <= i; j++) total += points[j];
        decimal sma = total / Math.Min(i + 1, m);
        Check(simple[i], (double)sma, "SMA " + i);
        Check(exponential[i], (double)ema, "EMA " + i);
        Check(spread[i], (double)(ema - sma), "spread " + i);
        Check(spread[i], exponential[i] - simple[i], "modes", 0);
    }
}

var defaults = new SGMAR();
Check(defaults.RSIPeriod, 14, "RSI period");
Check(defaults.MAPeriod, 8, "average period");
Check(defaults.Output, 0, "output");
var constant = Enumerable.Repeat(100d, 1000).ToArray();
var tie = constant.Select((p, i) => i < 20 ? p : i == 20 ? 115d : 102d).ToArray();
Check(Run(tie)[28], 50, "equal positive averages");
Check(Run(tie, mode: 1)[28], 51.487995902044304, "EMA after equality");
Check(Run(tie, mode: 2)[28], 1.487995902044303, "spread after equality");
var rng = new Random(188);
double[] sample = Enumerable.Range(0, 159).Select(i => 90 + rng.Next(500) / 8.0).ToArray();
var before = sample.ToArray();
for (int n = 6; n <= 25; ++n)
    for (int m = 5; m <= 25; ++m)
        Compare(sample, n, m);
for (int n = 0; n <= 30; n++) Compare(sample[..n], 14, 8);
Compare(Enumerable.Range(0, 60).Select(i => (double)i).ToArray(), 25, 5);
Compare(Enumerable.Range(0, 60).Select(i => -i * 3d).ToArray(), 6, 25);
Compare(constant.Select((p, i) => i == 22 ? 150d : p).Take(120).ToArray(), 14, 8);
for (int mode = 0; mode <= 2; ++mode)
{
    foreach (var t in Run(constant, mode: mode)) Check(t, mode == 2 ? 0 : 50, "constant", 0);
    var full = Run(sample, mode: mode);
    for (int k = 1; k < sample.Length; k++)
    {
        var prefix = Run(sample[..k], mode: mode);
        for (int i = 0; i < k; i++) Check(prefix[i], full[i], "closed bar", 0);
    }
    foreach (var gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var split = Run([..sample, gap, ..sample], mode: mode);
        Check(split[sample.Length], double.NaN, "invalid");
        for (int i = 0; i < full.Count; i++) Check(split[i + full.Count + 1], full[i], "restart", 0);
    }
    foreach (double scale in new[] { 1e-310, 1e296, 1e-278, 1.0 })
    {
        var rescaled = Run(sample.Select(p => p * scale).ToArray(), mode: mode);
        for (int i = 0; i < full.Count; i++) Check(rescaled[i], full[i], "units");
    }
    var large = Run([double.MaxValue, -double.MaxValue, double.MaxValue, 0], mode: mode);
    var small = Run([1, -1, 1, 0], mode: mode);
    for (int i = 0; i < small.Count; ++i) Check(large[i], small[i], "overflow");
    var pause = Run([..tie, ..Enumerable.Repeat(102d, 40000), 105d], mode: mode);
    Check(pause[^2], mode == 2 ? 0 : 50, "long pause");
    Check(pause[^1], mode == 0 ? 56.25 : mode == 1 ? 550d / 9 : 550d / 9 - 56.25, "resume");
    var clamped = Run(sample, 0, 500, mode);
    var edge = Run(sample, 6, 25, mode);
    for (int i = 0; i < full.Count; ++i) Check(clamped[i], edge[i], "clamp", 0);
}
if (!before.SequenceEqual(sample)) throw new Exception("input changed");
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = data.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    foreach (int n in new[] { 6, 14, 25 })
        foreach (int m in new[] { 5, 8, 25 }) Compare(prices, n, m);
}
Console.WriteLine($"SGMAR: {checks} checks passed.");
