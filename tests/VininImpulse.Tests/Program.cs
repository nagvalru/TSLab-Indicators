using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new VininImpulse();
if (block.Period != 30 || block.MaPeriod != 5) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0, zeros = 0;
IDataBar Bar(double o, double c) =>
    new DataBar(DateTime.UnixEpoch, o, Math.Max(o, c), Math.Min(o, c), c, 1, 0);
IList<double> Run(IDataBar[] bars, int n = 30, int m = 5)
{
    feed.Bars = bars;
    block.Period = n;
    block.MaPeriod = m;
    return block.Execute(security);
}
void Equal(double actual, double expected, string id)
{
    if (!actual.Equals(expected) &&
        (!double.IsFinite(actual) || !double.IsFinite(expected) || Math.Sign(actual) != Math.Sign(expected) ||
         Math.Abs(actual - expected) > 2e-12 * Math.Max(1, Math.Abs(expected))))
        throw new Exception($"{id}: {actual:R} vs {expected:R}");
    checks++;
}

// Independent sums of decimal opening and closing prices. Compare sign as well as magnitude.
void Check(IDataBar[] bars, int n, int m, bool prefixes = false)
{
    var y = Run(bars, n, m);
    if (y.Count != bars.Length) throw new Exception("Length");
    for (int i = 0; i < bars.Length; ++i)
    {
        bool valid = i >= n + m - 1;
        decimal opens = 0, closes = 0;
        for (int t = i; valid && t > i - m; --t)
        {
            double c = bars[t].Close, o = bars[t - n].Open;
            valid = double.IsFinite(c) && double.IsFinite(o);
            if (!valid) break;
            opens += (decimal)o;
            closes += (decimal)c;
        }
        double expected = valid ? (double)((closes - opens) / (n * m)) : double.NaN;
        Equal(y[i], expected, $"n={n} m={m} i={i}");
        if (expected == 0) zeros++;
        if (!prefixes) continue;
        var prefix = Run(bars[..(i + 1)], n, m);
        if (!y.Take(i + 1).SequenceEqual(prefix)) throw new Exception("Prefix changed");
        if (valid && Run(bars[(i - n - m + 1)..(i + 1)], n, m)[^1] != y[i])
            throw new Exception("Earlier bars affected a complete window");
    }
}
foreach (var (n, m) in new[] { (29, 1), (181, 30), (30, 0), (60, 31) })
{
    try { Run([], n, m); throw new Exception("Invalid parameters accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
var rise = Enumerable.Range(0, 320).Select(i => Bar(100 + i, 101 + i)).ToArray();
if (Run([]).Count != 0) throw new Exception("Empty");
Equal(Run(rise[..34])[^1], double.NaN, "Warmup");
Equal(Run(rise[..35])[^1], 31.0 / 30, "First result");
Equal(Run(rise.Reverse().Select(b => Bar(b.Close, b.Open)).ToArray())[^1], -31.0 / 30, "Falling");
var gaps = rise.ToArray();
gaps[3] = Bar(double.NaN, 0);
gaps[100] = Bar(0, double.PositiveInfinity);
gaps[200] = Bar(100, double.NaN);
gaps[230] = Bar(double.NegativeInfinity, 0);
var spike = Enumerable.Repeat(Bar(100, 100), 344).ToArray();
spike[190] = Bar(70, 100);
foreach (int n in new[] { 30, 31, 90, 180 })
foreach (int m in new[] { 1, 3, 4, 5, 30 })
{
    Check(gaps, n, m, true);
    Check(spike, n, m);
    Check(rise[..20], n, m);
}
var flat = Enumerable.Repeat(Bar(17, 17), 310).ToArray();
Check(flat, 30, 5);
var tie = Enumerable.Repeat(Bar(0, 0), 33).ToArray();
tie[0] = Bar(0.3, 0);
tie[31] = Bar(0, 0.1);
tie[32] = Bar(0, 0.2);
Equal(Run(tie, 30, 3)[^1], 0, "Decimal tie");
tie[32] = Bar(0, 0.20000000000001);
if (Run(tie, 30, 3)[^1] <= 0) throw new Exception("Small positive move lost");
tie[32] = Bar(0, 0.19999999999999);
if (Run(tie, 30, 3)[^1] >= 0) throw new Exception("Small negative move lost");
var extremes = Enumerable.Repeat(Bar(-double.MaxValue, double.MaxValue), 300).ToArray();
Equal(Run(extremes, 30, 30)[^1], double.MaxValue / 15, "Large prices");
var sample = Enumerable.Range(0, 382).Select(i => Bar(((i * 13) % 103 - 50) / 10.0,
    ((i * 31 + 1) % 157 - 75) / 10.0)).ToArray();
for (int n = 30; n <= 180; n += 10)
for (int m = 1; m <= 30; ++m)
    Check(sample, n, m);
int count = 0;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var real = data.RootElement.GetProperty("Src").EnumerateArray().Select(p =>
        Bar(p.GetProperty("open").GetDouble(), p.GetProperty("close").GetDouble())).ToArray();
    count = real.Length;
    if (count < 210) throw new Exception("Insufficient data");
    zeros = 0;
    for (int n = 30; n <= 180; n += 10)
    for (int m = 1; m <= 30; ++m)
        Check(real, n, m);
    Console.WriteLine($"Real zero readings: {zeros}");
}
Console.WriteLine($"VininImpulse passed {checks} values, real bars {count}.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
