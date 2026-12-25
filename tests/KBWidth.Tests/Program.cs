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

var block = new KBWidth();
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

Check(block.AtrPeriod == 10 && block.BandsPeriod == 20 && block.BandsMultiplier == 2 &&
      block.NormPeriod == 0 && block.Smooth == 0, "defaults");
Check(typeof(KBWidth).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 5,
      "parameter count");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
feed.Bars = [Candle(0, 100, 4), Candle(1, 120, 2), Candle(2, 100, 2), Candle(3, 100, 1)];
block.BandsPeriod = 3;
block.AtrPeriod = 2;
var width = block.Execute(source);
Near(width[0], 0, "ATR starts at zero");
Near(width[1], 40, "up gap");
Near(width[2], 400 * (44.0 / 3) / 105, "down gap and running mean");
Near(width[3], 400 * (22.0 / 3 + 1) / 102.5, "Wilder smoothing");
feed.Bars[1] = Candle(1, 102, 2);
Near(block.Execute(source)[1], 800.0 / 101, "revised input");
Near(width[1], 40, "old output independent");
var other = DispatchProxy.Create<ISecurity, Stub>();
((Stub)(object)other).Bars = [Candle(0, 20, 2), Candle(1, 20, 2)];
Near(block.Execute(other)[1], 40, "another instrument");
Near(block.Execute(source)[1], 800.0 / 101, "first instrument");

foreach (var bad in new KBWidth[] {
    new() { AtrPeriod = 0 }, new() { BandsPeriod = -1 }, new() { NormPeriod = -1 },
    new() { BandsMultiplier = double.PositiveInfinity }, new() { Smooth = -1 } })
    Check(bad.Execute(source).All(double.IsNaN), "invalid parameter");

feed.Bars = [Candle(0, 1), Candle(1, -1, 3), Candle(2, 10), Candle(3, 10)];
Check(double.IsNaN(block.Execute(source)[1]), "nonzero range at zero middle");
block.NormPeriod = 2;
var missing = block.Execute(source);
Check(double.IsNaN(missing[1]) && double.IsNaN(missing[2]) && double.IsFinite(missing[3]),
    "recover when invalid sample leaves window");

var input = Enumerable.Range(0, 420).Select(i => Candle(i, 100 + 5 * Math.Sin(.19 * i) +
    (i > 208 ? -11 : 0), 1 + .3 * Math.Cos(.07 * i))).ToArray();
foreach (int n in new[] { 10, 20, 50, 100, 200 })
foreach (double scale in new[] { 1, 1.5, 2, 3 })
{
    feed.Bars = input;
    block = new() { BandsPeriod = n, BandsMultiplier = scale };
    var channel = new KeltnerBands { MaPeriod = n, AtrCoeff = scale };
    var top = channel.Execute(source);
    channel.BandMode = 0;
    var mid = channel.Execute(source);
    channel.BandMode = 2;
    var low = channel.Execute(source);
    var raw = block.Execute(source);
    for (int i = 0; i < input.Length; ++i)
        Near(raw[i], 100 * (top[i] - low[i]) / mid[i], "three lines");

    foreach (int norm in new[] { 0, 1, 3, 50, 100, int.MaxValue })
    {
        feed.Bars = input;
        block.NormPeriod = norm;
        block.Smooth = 0;
        var normalized = block.Execute(source);
        for (int i = 0; i < raw.Count; ++i)
        {
            double expected = raw[i];
            if (norm > 0)
            {
                double min = raw[i], max = raw[i];
                for (int j = Math.Max(0, i - norm + 1); j < i; ++j)
                {
                    min = Math.Min(min, raw[j]);
                    max = Math.Max(max, raw[j]);
                }
                expected = max == min ? 0 : (raw[i] - min) / (max - min);
            }
            Near(normalized[i], expected, "independent window scan");
        }
        foreach (int smooth in new[] { 0, 1, 10, 20 })
        {
            feed.Bars = input;
            block.Smooth = smooth;
            var full = block.Execute(source);
            Check(full.Take(60 + smooth).SequenceEqual(normalized.Take(60 + smooth)), "JMA prefix");
            foreach (int count in new[] { 0, 1, 9, 10, 11, 20, 49, 50, 51, 70, 71, 80, 81, 209, 419 })
            {
                feed.Bars = input[..count];
                Check(block.Execute(source).SequenceEqual(full.Take(count)), "prefix");
            }
        }
    }
}

if (args.Length != 0)
{
    using var file = File.OpenRead(args[0]);
    var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    int cases = 0, unavailable = 0, numbers = 0, missingCount = 0;
    double maxError = 0;
    foreach (var r in JsonSerializer.Deserialize<Sample[]>(file, options)!)
    {
        ++cases;
        feed.Bars = r.Bars.Select((x, i) => (IDataBar)new DataBar(date.AddMinutes(i),
            x[0], x[1], x[2], x[3], 100, 0)).ToArray();
        block = new() { BandsPeriod = r.Period, AtrPeriod = r.Atr,
            BandsMultiplier = r.Mult, NormPeriod = r.Norm, Smooth = r.Smooth };
        var y = block.Execute(source);
        Check(y.Count == feed.Bars.Length, "length");
        if (r.Y == null)
        {
            ++unavailable;
            Check(y.Count < Math.Max(1, r.Smooth), "original short input");
            block.Smooth = 0;
            Check(y.SequenceEqual(block.Execute(source)), "short input response");
            continue;
        }
        for (int i = 0; i < y.Count; ++i)
        {
            if (double.IsNaN(r.Y[i]))
            {
                ++missingCount;
                Check(double.IsNaN(y[i]), "missing");
                continue;
            }
            ++numbers;
            double error = Math.Abs(y[i] - r.Y[i]);
            if (error > 1e-8 || !double.IsFinite(error))
                throw new Exception($"{r.Key} p={r.Period} norm={r.Norm} smooth={r.Smooth} bar={i} actual={y[i]:R} expected={r.Y[i]:R}");
            maxError = Math.Max(maxError, error);
            checks++;
        }
    }
    Console.WriteLine($"Original: {cases} cases, {unavailable} short, {numbers} numbers, {missingCount} NaN, max error {maxError:G5}");
    Check(numbers > 0 && maxError <= 1e-8, "original");
}
Console.WriteLine($"PASS: {checks} checks");

feed.Bars = Enumerable.Range(0, 100000).Select(i => Candle(i, 100 + 5 * Math.Sin(.13 * i), 1)).ToArray();
foreach (int n in new[] { 20, 50, 100, 200 })
foreach (var (norm, smooth) in new[] { (0, 0), (50, 0), (100, 10), (0, 20) })
{
    block = new() { BandsPeriod = n, NormPeriod = norm, Smooth = smooth };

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
    Console.WriteLine(FormattableString.Invariant($"100000 bars period {n} norm {norm} smooth {smooth}: {ms[3]:F3} ms median, {bytes} B allocated"));
}

record Sample(string Key, int Period, int Atr, double Mult, int Norm, int Smooth, double[][] Bars, double[]? Y);
public class Stub : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
