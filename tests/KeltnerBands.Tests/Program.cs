using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var date = new DateTime(2026, 12, 7, 23, 30, 0);
IDataBar Candle(int i, double c, double r = 0) =>
    new DataBar(date.AddMinutes(i), c, c + r, c - r, c, 100, 0);

var block = new KeltnerBands();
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

Check(block.AtrPeriod == 10 && block.MaPeriod == 20 && block.AtrCoeff == 2 &&
      block.BandMode == 1 && block.MaMode == 2, "defaults");
Check(typeof(KeltnerBands).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 5,
      "parameter count");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
feed.Bars = [Candle(0, 100, 3), Candle(1, 120, 2), Candle(2, 100, 2), Candle(3, 100, 1)];
block.MaPeriod = 3;
block.AtrPeriod = 2;
var upper = block.Execute(source);
Near(upper[0], 100, "ATR starts at zero");
Near(upper[1], 132, "up gap");
Near(upper[2], 105 + 88.0 / 3, "down gap and running mean");
Near(upper[3], 102.5 + 44.0 / 3 + 2, "Wilder smoothing");
block.BandMode = 0;
Near(block.Execute(source)[1], 110, "middle");
feed.Bars[1] = Candle(1, 102, 2);
Near(block.Execute(source)[1], 101, "revised input");
Near(upper[1], 132, "old output is independent");
var other = DispatchProxy.Create<ISecurity, Stub>();
((Stub)(object)other).Bars = [Candle(0, 7), Candle(1, 9)];
Near(block.Execute(other)[1], 8, "another instrument");
Near(block.Execute(source)[1], 101, "first instrument");

foreach (var bad in new KeltnerBands[] {
    new() { AtrPeriod = 0 }, new() { MaPeriod = -1 }, new() { AtrCoeff = double.PositiveInfinity },
    new() { BandMode = 3 }, new() { MaMode = -1 }, new() { MaMode = 8 } })
    Check(bad.Execute(source).All(double.IsNaN), "invalid parameter");

int Start(int m, int n) => m switch {
    1 => n / 2, 3 or 7 => n, 5 => n + (int)Math.Round(Math.Sqrt(n)) - 1, _ => 0 };
var input = Enumerable.Range(0, 420).Select(i => Candle(i, 100 + 5 * Math.Sin(.19 * i) +
    (i > 208 ? -11 : 0), 1 + .3 * Math.Cos(.07 * i))).ToArray();
for (int mode = 0; mode < 8; ++mode)
foreach (int n in new[] { 10, 15, 20, 50, 100, 200 })
{
    feed.Bars = input;
    block = new() { MaMode = mode, MaPeriod = n, AtrPeriod = 10, AtrCoeff = 1.5 };
    var top = block.Execute(source);
    block.BandMode = 0;
    var mid = block.Execute(source);
    block.BandMode = 2;
    var low = block.Execute(source);
    for (int i = 0; i < input.Length; ++i)
    {
        if (i < Start(mode, n))
            Check(double.IsNaN(mid[i]) && double.IsNaN(low[i]) && double.IsNaN(top[i]), "warm-up");
        else
        {
            Check(double.IsFinite(top[i]) && top[i] >= mid[i] && mid[i] >= low[i], "order");
            Near((top[i] + low[i]) / 2, mid[i], "symmetry");
        }
    }
    foreach (int count in new[] { 0, 1, n / 2, n - 1, n, n + 1, n + 60, n + 61, 209, 240, 419 })
    {
        feed.Bars = input[..count];
        for (int j = 0; j < 3; j++)
        {
            block.BandMode = j;
            var expected = j == 0 ? mid : j == 1 ? top : low;
            Check(block.Execute(source).SequenceEqual(expected.Take(count)), "prefix");
        }
    }
}

if (args.Length != 0)
{
    using var file = File.OpenRead(args[0]);
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    int cases = 0, unavailable = 0, warmup = 0;
    var counts = new int[8];
    var errors = new double[8];
    var samples = JsonSerializer.Deserialize<Sample[]>(file, options)!;
    var histories = samples.Where(s => s.Bars != null).GroupBy(s => (s.Key, s.N))
        .ToDictionary(g => g.Key, g => g.First().Bars!);
    foreach (var record in samples)
    {
        ++cases;
        int m = record.Mode, p = record.Period;
        feed.Bars = histories[(record.Key, record.N)].Select((x, i) => (IDataBar)new DataBar(date.AddMinutes(i),
            x[0], x[1], x[2], x[3], 100, 0)).ToArray();
        block = new() { MaMode = m, MaPeriod = p, BandMode = record.Band,
            AtrPeriod = record.Atr, AtrCoeff = record.Mult };
        var y = block.Execute(source);
        Check(y.Count == feed.Bars.Length, "length");
        if (record.Y == null) ++unavailable;
        for (int i = 0; i < y.Count; ++i)
        {
            if (i < Start(m, p))
            {
                ++warmup;
                Check(double.IsNaN(y[i]), "no early price");
                continue;
            }
            Check(double.IsFinite(y[i]), "finite");
            if (record.Y == null) continue;
            double diff = Math.Abs(y[i] - record.Y[i]);
            if (diff > 1e-8 && !(errors[m] > 1e-8))
                Console.WriteLine($"FAIL {record.Key} mode={m} period={p} index={i} actual={y[i]:R} expected={record.Y[i]:R}");
            errors[m] = Math.Max(errors[m], diff);
            counts[m]++;
        }
    }
    Console.WriteLine($"Original: {cases} cases, {unavailable} unavailable, {warmup} warmup bars, {counts.Sum()} comparable values");
    for (int m = 0; m < 8; ++m)
        Console.WriteLine($"mode {m}: {counts[m]} max difference {errors[m]:G5}");
    Check(counts.All(c => c > 0) && errors.All(e => e < 1e-8), "original");
}
Console.WriteLine($"PASS: {checks} checks");

feed.Bars = Enumerable.Range(0, 100000).Select(i => Candle(i, 100 + 5 * Math.Sin(.13 * i), 1)).ToArray();
foreach (int n in new[] { 20, 50, 100, 200 })
for (int mode = 0; mode <= 7; ++mode)
{
    block = new() { MaMode = mode, MaPeriod = n };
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
    Console.WriteLine(FormattableString.Invariant($"100000 bars period {n} mode {mode}: {ms[3]:F3} ms median, {bytes} B allocated"));
}

record Sample(string Key, int N, int Mode, int Period, int Band, int Atr, double Mult, double[][]? Bars, double[]? Y);
public class Stub : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
