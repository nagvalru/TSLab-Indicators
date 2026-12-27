using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, BarFeed>();
var feed = (BarFeed)(object)source;
var block = new StarcBands();
int checks = 0;
double maxError = 0;

static IDataBar Bar(int minute, double high, double low, double close) =>
    new DataBar(new DateTime(2026, 12, 10).AddMinutes(minute), close, high, low, close, 100, 0);

void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}

void Equal(double actual, double expected, int i)
{
    double error = Math.Abs(actual - expected);
    if (!double.IsFinite(error) || error > 1e-8)
        throw new InvalidOperationException($"Bar {i}, EMA {block.BandsPeriod}, ATR {block.ATRperiod}, line {block.BandMode}, multiplier {block.Multiplier}: {actual:R} vs {expected:R}");
    checks++;
    maxError = Math.Max(error, maxError);
}

void Reject(Action run)
{
    try { run(); }
    catch (ArgumentException) { checks++; return; }
    throw new Exception("Invalid argument accepted.");
}

Check(block is { ATRperiod: 15, BandMode: 1, BandsPeriod: 10, Multiplier: 2 }, "Defaults");
Reject(() => block.Execute(null!));
Reject(() => new StarcBands { BandsPeriod = 0 }.Execute(source));
Reject(() => new StarcBands { ATRperiod = -1 }.Execute(source));
foreach (var value in new[] { -1, 3 }) Reject(() => new StarcBands { BandMode = value }.Execute(source));
foreach (var value in new[] { -0.5, double.NaN, double.PositiveInfinity })
    Reject(() => new StarcBands { Multiplier = value }.Execute(source));
Check(block.Execute(source).Count == 0, "Empty series");

feed.Bars = [Bar(0, 102, 98, 100), Bar(1, 115, 113, 114), Bar(2, 94, 91, 92)];
var gap = block.Execute(source);
Equal(gap[0], 108, 0);
Equal(gap[1], 100 + 28.0 / 11 + 19, 1);
Equal(gap[2], ((100 + 28.0 / 11) * 9 + 2 * 92) / 11 + 28, 2);

// An independent decimal reference uses the three candidate true ranges.
// Seed ATR from all n+1 observations, then use Wilder's recursion.
void Sweep(IDataBar[] bars)
{
    feed.Bars = bars;
    var c = bars.Select(b => (decimal)b.Close).ToArray();
    var tr = bars.Select((b, i) =>
    {
        decimal h = (decimal)b.High, l = (decimal)b.Low;
        return i == 0 ? h - l : new[] { h - l, Math.Abs(h - c[i - 1]), Math.Abs(l - c[i - 1]) }.Max();
    }).ToArray();
    for (int n = 5; n <= 20; n++)
    {
        var atr = new decimal[c.Length];
        for (int i = 0; i < c.Length; i++)
            atr[i] = i <= n ? tr.Take(i + 1).Average() : atr[i - 1] + (tr[i] - atr[i - 1]) / n;
        for (int p = 5; p <= 20; p++)
        {
            var ema = new decimal[c.Length];
            ema[0] = c[0];
            for (int i = 1; i < c.Length; i++)
                ema[i] = (2 * c[i] + (p - 1) * ema[i - 1]) / (p + 1);
            block.ATRperiod = n;
            block.BandsPeriod = p;
            for (int k = 10; k <= 20; k++)
            {
                block.Multiplier = k / 10.0;
                for (int line = 0; line < 3; line++)
                {
                    block.BandMode = line;
                    var values = block.Execute(source);
                    Check(values.Count == c.Length, "Output length");
                    decimal factor = line == 0 ? 0 : (line == 1 ? k : -k) / 10m;
                    for (int i = 0; i < c.Length; i++)
                        Equal(values[i], (double)(ema[i] + factor * atr[i]), i);
                }
            }
        }
    }
}

var sample = Enumerable.Range(0, 321).Select(i =>
{
    double c = i < 30 ? 0 : (i * 73 % 181 - 90) * 0.125;
    return Bar(i, c + i % 7, c - i % 11, c);
}).ToArray();
Sweep(sample);
foreach (int line in new[] { 0, 1, 2 })
{
    block = new StarcBands { BandMode = line };
    feed.Bars = sample;
    var full = block.Execute(source);
    for (int len = 1; len <= sample.Length; len++)
    {
        feed.Bars = sample[..len];
        var prefix = block.Execute(source);
        Check(prefix.SequenceEqual(full.Take(len)), $"Recalculation, line {line}, length {len}");
    }
    feed.Bars = [Bar(0, 2, 0, 1), Bar(1, 5, 0, double.NaN), Bar(2, 7, 4, 6),
                 Bar(3, double.PositiveInfinity, 8, 9), Bar(4, 21, 20, 20)];
    var broken = block.Execute(source);
    Check(double.IsNaN(broken[1]), "Missing close");
    double sign = line == 0 ? 0 : line == 1 ? 2 : -2;
    Equal(broken[2], 6 + sign * 3, 2);
    if (line == 0) Equal(broken[3], 6 + 6.0 / 11, 3);
    else Check(double.IsNaN(broken[3]), "Missing high");
    Equal(broken[4], (9 * (6 + 6.0 / 11) + 40) / 11 + sign * 12, 4);
    feed.Bars = Enumerable.Range(0, 100).Select(i => Bar(i, -10, -10, -10)).ToArray();
    Check(block.Execute(source).All(v => v == -10), "Flat negative series");
}

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var root = data.RootElement;
    feed.Bars = root.GetProperty("Src").EnumerateArray().Select((b, i) =>
        Bar(i, b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    var ema = root.GetProperty("Exponential");
    var atr = root.GetProperty("Wilder");
    Check(feed.Bars.Length > 16, "Need history beyond the seed");
    foreach (int line in new[] { 0, 1, 2 })
    {
        block = new StarcBands { BandMode = line };
        var result = block.Execute(source);
        for (int i = 0; i < result.Count; i++)
            Equal(result[i], ema[i].GetDouble() + (line == 0 ? 0 : line == 1 ? 2 : -2) * atr[i].GetDouble(), i);
    }
    Console.WriteLine($"Native EMA and Wilder ATR: {feed.Bars.Length} bars per line.");
}
Console.WriteLine($"STARC Bands: {checks} checks passed, max absolute error {maxError:R}.");

public class BarFeed : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
