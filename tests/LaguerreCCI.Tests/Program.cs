using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}
void Close(double a, double b, string name, double eps = 2e-8)
{
    Require(a == b || double.IsNaN(a) && double.IsNaN(b) ||
        double.IsFinite(a) && double.IsFinite(b) && Math.Abs(a - b) <= eps,
        $"{name}: expected {b:R}, got {a:R}");
}

var block = new LaguerreCCI();
Require(block.CCIperiod == 14 && block.Gamma == 0.5 && block.NormaPeriod == 0, "defaults");
Require(block.Execute(Array.Empty<double>()).Count == 0, "empty");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
foreach (var bad in new LaguerreCCI[] {
    new() { CCIperiod = 3 }, new() { CCIperiod = 51 }, new() { NormaPeriod = -1 },
    new() { NormaPeriod = 61 }, new() { Gamma = -0.1 }, new() { Gamma = 1.01 },
    new() { Gamma = double.NaN }, new() { Gamma = double.PositiveInfinity } })
{
    try { bad.Execute(new double[1]); throw new Exception("range"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

// The first two prices outside a 14-bar window must not enter the denominator.
var jump = Enumerable.Repeat(100d, 70).ToArray();
jump[^1] = 106;
var linear = new LaguerreCCI { Gamma = 0 };
Close(linear.Execute(jump)[^1], 5 * 14 / (0.015 * 18), "impulse");
jump[^15] = jump[^16] = 150;
Close(linear.Execute(jump)[^1], 5 * 14 / (0.015 * 18), "outside");
Close(linear.Execute(jump[^14..])[^1], 5 * 14 / (0.015 * 18), "first full window");
Close(linear.Execute(new[] { 100d, 106 })[1], 10 / (0.015 * 6), "two bars");
foreach (int k in Enumerable.Range(0, 11))
foreach (double price in new[] { -120.3, 0, 0.01, 100, 1000000000.1 })
foreach (int norm in new[] { 0, 1, 60 })
{
    var flat = Enumerable.Repeat(price, 1100).ToArray();
    foreach (var x in new LaguerreCCI { Gamma = k / 10d, NormaPeriod = norm }.Execute(flat))
        Require(x == 0, "constant");
}
foreach (var g in new[] { 0, 0.5, 0.9, 0.99 })
{
    var pulse = Enumerable.Repeat(100d, 7000).ToArray();
    pulse[1] = 101;
    var y = new LaguerreCCI { Gamma = g, NormaPeriod = 60 }.Execute(pulse);
    Require(y[1] == 100 && y[^1] == 0 && y.All(double.IsFinite), "settling");
}

var random = new Random(123);
var series = Enumerable.Range(0, 240).Select(i => 10 + Math.Sin(i * .9) + random.NextDouble()).ToArray();
var gaps = series.ToArray();
gaps[0] = gaps[20] = double.NaN;
gaps[21] = gaps[60] = double.NegativeInfinity;
gaps[46] = double.PositiveInfinity;
foreach (int p in Enumerable.Range(4, 47))
foreach (int k in Enumerable.Range(0, 11))
    Check(series, p, k / 10.0, k % 2 == 0 ? 0 : 20);
foreach (int norm in Enumerable.Range(0, 61))
    Check(gaps, 14, 0.5, norm);
foreach ((int p, double g, int n) in new[] { (4, 0d, 0), (14, 0.5, 0), (50, 1.0, 60), (14, 0.87, 12) })
{
    Check(Enumerable.Range(0, 320).Select(i => i * 0.125).ToArray(), p, g, n);
    Check(Enumerable.Range(0, 320).Select(i => 1e10 - i * 0.125).ToArray(), p, g, n);
    Check(gaps, p, g, n);
    var h = new LaguerreCCI { CCIperiod = p, Gamma = g, NormaPeriod = n };
    var full = h.Execute(gaps);
    for (int i = 1; i <= gaps.Length; i++)
        Require(full.Take(i).SequenceEqual(h.Execute(gaps[..i])), $"prefix {i}");
    Require(h.Execute(gaps[61..]).SequenceEqual(full.Skip(61)), "gap recovery");
    Require(h.Execute(gaps).SequenceEqual(full), "repeated calculation");
    if (args.Length != 0)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
        foreach (var key in new[] { "TP", "Src" })
            Check(doc.RootElement.GetProperty(key).EnumerateArray()
                .Select(x => key == "TP" ? x.GetDouble() : x.GetProperty("close").GetDouble()).ToArray(), p, g, n);
    }
}
var large = Enumerable.Range(0, 250000).Select(i => series[i % series.Length]).ToArray();
Check(large, 14, 0.5, 20);
Console.WriteLine($"LaguerreCCI: {checks:N0} checks passed.");

void Check(double[] x, int period, double gamma, int norm)
{
    var copy = x.ToArray();
    var y = new LaguerreCCI { CCIperiod = period, Gamma = gamma, NormaPeriod = norm }.Execute(x);
    Require(x.SequenceEqual(copy) && y.Count == x.Length, "input");
    var raw = new double[x.Length];
    int start = 0;
    double a = 0, b = 0, c = 0, d = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            Require(double.IsNaN(y[i]), "gap");
            start = i + 1;
            a = b = c = d = 0;
            continue;
        }
        // Direct four-stage filter with a fixed origin for each segment.
        var u = (1 - gamma) * (x[i] - x[start]) + gamma * a;
        var v = -gamma * u + a + gamma * b;
        var w = -gamma * v + b + gamma * c;
        d = -gamma * w + c + gamma * d;
        (a, b, c) = (u, v, w);
        double mid = (a + 2 * b + 2 * c + d) / 6;
        int n = Math.Min(period, i - start + 1);
        double sum = 0;
        for (int j = 0; j < n; ++j) sum += Math.Abs(x[i - j] - x[start] - mid);
        raw[i] = sum == 0 ? 0 : (x[i] - x[start] - mid) / (0.015 * (sum / n));
        double expected = raw[i];
        if (norm > 0 && expected != 0)
        {
            int from = Math.Max(start, i - norm + 1);
            var window = raw.AsSpan(from, i - from + 1);
            double high = expected, low = expected;
            foreach (double z in window) { high = Math.Max(high, z); low = Math.Min(low, z); }
            expected = 100 * expected / (expected > 0 ? high : -low);
        }
        Close(y[i], expected, $"bar {i}, period {period}, gamma {gamma}, norm {norm}");
        if (norm > 0) Require(Math.Abs(y[i]) <= 100, "normalization");
    }
}
