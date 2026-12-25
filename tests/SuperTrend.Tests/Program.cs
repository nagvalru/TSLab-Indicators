using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var date = new DateTime(2026, 12, 7, 23, 30, 0);
IDataBar Candle(int i, double c, double r = 0) =>
    new DataBar(date.AddMinutes(i), c, c + r, c - r, c, 100, 0);

var block = new SuperTrend();
int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}
void Near(double actual, double expected, string where)
{
    Check(actual.Equals(expected) || Math.Abs(actual - expected) < 1e-8, $"{where}: {actual:R} vs {expected:R}");
}

Check(block.ATRPeriod == 7 && block.ATRmultiplier == 2, "defaults");
Check(typeof(SuperTrend).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 2, "parameter count");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");

double[] Line(int period, double multiplier, params double[] closes)
{
    feed.Bars = closes.Select((c, i) => Candle(i, c)).ToArray();
    return new SuperTrend { ATRPeriod = period, ATRmultiplier = multiplier }.Execute(source).ToArray();
}
Check(Line(7, 2, 100, 100, 100).SequenceEqual(new double[] { 0, 0, 100 }), "shorter than period");
Check(Line(7, 2, 100, 100, 100, 100, 100, 100, 100, 100).Skip(2).All(x => x == 100), "flat");
Check(Line(7, 2, 0, 0, 0, 0).All(x => x == 0), "zero");
Check(Line(1, 2, 100, 101, 103)[2] == 99, "period one, gap");
Near(Line(2, 2, 100, 101, 103)[2], 103 - 2 * (1 + 4) / 3.0, "increasing weights");
Near(Line(3, 2, 100, 101, 103, 106)[3], 103, "at the first full window the line cannot fall after a touch");
Near(Line(7, 2, 100, 100, 100, 100, 100, 100, 100, 100, 100, 95)[9], 97.5, "equal then down");
Check(Line(1, 2, 100, 100, 100, 95)[3] == 100, "previous equality is not a switch");
Check(Line(1, 2, 100, 100, 100, 95, 100)[4] == 90, "touch from below");
Check(Line(0, 2, 1, 1, 1).All(double.IsNaN), "invalid period");
Check(Line(7, double.NaN, 1, 1, 1).All(double.IsNaN), "invalid factor");
var broken = Line(7, 2, 100, 100, 100, double.NaN, 101);
Check(broken[2] == 100 && broken.Skip(3).All(double.IsNaN), "missing input");

double[] Reference(IDataBar[] bars, int p, double mult)
{
    var tr = new double[bars.Length];
    var levels = new double[bars.Length];
    for (int i = 1; i < bars.Length; i++)
    {
        double prev = bars[i - 1].Close, h = bars[i].High, l = bars[i].Low;
        tr[i] = Math.Max(h - l, Math.Max(Math.Abs(prev - l), Math.Abs(prev - h)));
        if (i == 1) continue;
        double weighted = 0;
        if (i >= p)
            for (int k = 1; k <= p; ++k)
                weighted += k * tr[i - p + k];
        double margin = mult * (weighted / (p * (p + 1.0) / 2));
        double last = levels[i - 1];
        int side = bars[i].Close < last ? -1 : 1;
        double next = 0.5 * (h + l) - side * margin;
        if (side * (prev - last) >= 0 && side * (next - last) < 0) next = last;
        levels[i] = next;
    }
    return levels;
}

var input = Enumerable.Range(0, 480).Select(i =>
{
    double c = i == 205 ? -5 : 120 + 8 * Math.Sin(.16 * i) + .25 * (i % 7);
    return (IDataBar)new DataBar(date.AddMinutes(i), c, c + i % 5, c - i % 3, c, 100, 0);
}).ToArray();
foreach (int p in new[] { 1, 2, 3, 7, 14, 30, 500, int.MaxValue })
foreach (double f in new[] { 2, 2.1, 3, 15 })
{
    block = new() { ATRPeriod = p, ATRmultiplier = f };
    feed.Bars = input;
    var all = block.Execute(source);
    Check(all.SequenceEqual(Reference(input, p, f)), "independent reference");
    for (int i = 0; i <= input.Length; ++i)
    {
        feed.Bars = input[..i];
        Check(block.Execute(source).SequenceEqual(all.Take(i)), $"prefix {p}/{f}/{i}");
    }
    feed.Bars = [Candle(0, 21), Candle(1, 20), Candle(2, 15)];
    Check(block.Execute(source).SequenceEqual(Reference(feed.Bars, p, f)), "alternate source");
    feed.Bars = input;
    Check(block.Execute(source).SequenceEqual(all), "no stale state");
}
if (args.Length != 0)
{
    using var file = File.OpenRead(args[0]);
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    int cases = 0, repaired = 0, numbers = 0;
    foreach (var r in JsonSerializer.Deserialize<Sample[]>(file, options)!)
    {
        ++cases;
        feed.Bars = r.Bars.Select((x, i) => (IDataBar)new DataBar(date.AddMinutes(i),
            x[0], x[1], x[2], x[3], 100, 0)).ToArray();
        block = new() { ATRPeriod = r.Atr, ATRmultiplier = r.Mult };
        var y = block.Execute(source);
        Check(y.Count == feed.Bars.Length, "length");
        if (r.Y == null)
        {
            ++repaired;
            Check(y.Count >= 3 && y.Count < r.Atr && r.Error == "NullReferenceException", "original failure");
            Check(y.SequenceEqual(Reference(feed.Bars, r.Atr, r.Mult)), "defined short input");
            continue;
        }
        Check(y.SequenceEqual(r.Y), $"original {r.Key} {r.Atr}/{r.Mult}/{r.Y.Length}");
        numbers += y.Count;
    }
    Console.WriteLine($"Original: {cases} cases, {repaired} short, {numbers} exact readings");
    Check(numbers > 0, "reference length");
}
Console.WriteLine($"PASS: {checks} checks");
var bench = Enumerable.Range(0, 100001).Select(i => Candle(i, 100 + 5 * Math.Sin(.13 * i), 1)).ToArray();
foreach (int n in new[] { 1, 7, 14, 30 })
foreach (int count in new[] { 100000, 100001 })
{
    feed.Bars = bench[..count];
    block = new() { ATRPeriod = n };


    for (int j = 0; j < 3; j++) block.Execute(source);
    var ms = new double[7];
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    for (int j = 0; j < ms.Length; j++)
    {
        long start = Stopwatch.GetTimestamp();
        var output = block.Execute(source);
        ms[j] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        GC.KeepAlive(output);
    }
    bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / ms.Length;
    Array.Sort(ms);
    Console.WriteLine(FormattableString.Invariant($"{count} bars period {n}: {ms[3]:F3} ms median, {bytes} B allocated"));
}


record Sample(string Key, int Atr, double Mult, double[][] Bars, double[]? Y, string? Error);
public class Stub : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
