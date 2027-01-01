using System.Globalization;
using System.Diagnostics;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    ++checks;
}
var security = DispatchProxy.Create<ISecurity, Stub>();
var epoch = new DateTime(2026, 12, 8, 11, 0, 0);
IDataBar[] bars = [];
int interval = 1;
var unit = DataIntervals.SECONDS;
FinInfo? live = null;
IQueueData[]? asks = null, bids = null;
string symbol = "UpdateTime";
((Stub)(object)security).Read = method => method.Name switch
{
    "get_FinInfo" => live, "get_Symbol" => symbol, "get_Bars" => bars,
    "get_Interval" => interval, "get_IntervalBase" => unit,
    "GetBuyQueue" => bids, "GetSellQueue" => asks,
    _ => throw new NotSupportedException(method.Name)
};
IDataBar Bar(DateTime date)
{
    var b = DispatchProxy.Create<IDataBar, Stub>();
    ((Stub)(object)b).Read = m => m.Name switch { "get_Date" => date, "get_Close" => 222.5, _ => throw new NotSupportedException(m.Name) };
    return b;
}
var block = new FinInfoReaderLastUpdate();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-UpdateTime-");
try
{
    string file = Path.Combine(temp.FullName, "UpdateTime.fid");
    block.DataPath = temp.FullName;
    static long Utc(DateTime time, int offset = 3) =>
        DateTime.SpecifyKind(time.AddHours(-offset), DateTimeKind.Utc).ToBinary();

    static double Expected(DateTime time) => time == default ? 0 :
        double.Parse($"{time.Ticks / 10000000}.{time.Ticks % 10000000:D7}", CultureInfo.InvariantCulture);

    void Archive(params (DateTime update, DateTime trade)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, trade) in rows)
        {
            output.Write(Utc(time, time.Year == 2012 ? 4 : 3));
            output.Write(Utc(time.AddSeconds(5))); // Local receipt time is a separate field.
            output.Write(trade == default ? DateTime.SpecifyKind(default, DateTimeKind.Utc).ToBinary()
                : Utc(trade, trade.Year == 2012 ? 4 : 3));
            output.Write(new byte[41]);
            output.Write(108.5f);
            output.Write(new byte[104]);
        }
    }

    void Invalid()
    {
        try { block.Execute(security); throw new Exception("Invalid archive accepted"); }
        catch (InvalidDataException) { ++checks; }
    }

    void Expect(params double[] expected)
    {
        var actual = block.Execute(security);
        Check(actual.Count == expected.Length, "Bar count");
        for (int i = 0; i < actual.Count; i++)
            Check(expected[i] == actual[i], $"At {i} expected {expected[i]}, got {actual[i]}");
    }
    bars = [Bar(epoch.AddSeconds(3))];
    Expect(0);
    Check(!File.Exists(file), "Missing file");
    File.WriteAllBytes(file, []);
    Expect(0);
    Archive();
    Expect(0);

    var trade = new FinInfoReaderLastTradeUpdate { DataPath = block.DataPath };
    DateTime first = epoch.AddMilliseconds(125), next = epoch.AddMilliseconds(2375);
    DateTime third = epoch.AddDays(1).AddMilliseconds(1875);
    const double a = 63932324400.125, b = 63932324402.375, c = 63932410801.875;
    Archive((first, epoch.AddMilliseconds(-1875)), (next, epoch), (next, epoch.AddMilliseconds(1750)),
        (epoch.AddDays(1), default), (third, third.AddSeconds(-1)));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(x => Bar(epoch.AddSeconds(x))).ToArray();
    Expect(0, 0, a, a, b, b, b, b, b, b, 63932410800);
    var trades = trade.Execute(security);
    Check(trades[2] == 63932324398.125 && trades[4] == 63932324401.75 && trades[^1] == 0,
        "Independent trade timestamp and tie handling");
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(c);
    Check(first.Ticks / 1e7 != a, "Full tick count loses precision");
    unit = DataIntervals.TICK;
    bars = [Bar(first.AddTicks(-1)), Bar(first), Bar(next.AddTicks(-1)), Bar(next)];
    Expect(0, a, a, b);
    unit = DataIntervals.MINUTE;
    bars = [Bar(epoch.AddMinutes(-1)), Bar(epoch)];
    Archive((first, epoch.AddMilliseconds(-1875)));
    Expect(0, a);
    foreach (var dt in new[] { -1, 0, 1 })
    {
        Archive((epoch.AddTicks(dt), default));
        Expect(dt == -1 ? 63932324400 : 0, 63932324400);
        unit = DataIntervals.TICK;
        bars = [Bar(epoch)];
        Expect(dt <= 0 ? 63932324400 : 0);
        bars = [Bar(epoch.AddMinutes(-1)), Bar(epoch)];
        unit = DataIntervals.MINUTE;
    }
    unit = DataIntervals.SECONDS;
    DateTime winter = new(2012, 12, 10, 8, 15, 5), before2000 = new(1999, 12, 31, 23, 59, 59);
    Archive((before2000, default), (winter, default));
    bars = [Bar(before2000), Bar(winter)];
    Expect(Expected(before2000), Expected(winter));
    foreach (var (ticks, expected) in new[] { (-39, Math.BitDecrement(a)), (38, a), (39, Math.BitIncrement(a)) })
    {
        Archive((first.AddTicks(ticks), default));
        bars = [Bar(epoch)];
        Expect(expected);
    }

    File.WriteAllBytes(file, [3]);
    Invalid();
    File.WriteAllBytes(file, [4, 1]);
    Invalid();
    Archive((first, default));
    var data = File.ReadAllBytes(file);
    BitConverter.GetBytes(first.ToBinary()).CopyTo(data, 1);
    File.WriteAllBytes(file, data);
    Invalid();
    File.Delete(file);

    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    live = new FinInfo { LastUpdate = first, LastPrice = 108.5 };
    Expect(a, a, a);
    long length = new FileInfo(file).Length;
    Check(length == 174 && BitConverter.ToInt64(File.ReadAllBytes(file), 1) == Utc(first), "Update timestamp");
    live = new FinInfo { LastUpdate = epoch.AddSeconds(1), LastPrice = 108.5 };
    Expect(a, a, a);
    Check(new FileInfo(file).Length == length, "Skip a change to the timestamp alone");
    live = new FinInfo { LastUpdate = next, LastPrice = 108.75 };
    Parallel.For(0, 8, _ => {
        if (block.Execute(security)[2] != b) throw new Exception("Missing price update");
    });
    Expect(a, a, b);
    Check(new FileInfo(file).Length == length + 173, "Only one price update");
    live = new FinInfo { LastUpdate = epoch, LastPrice = 105 };
    Expect(a, a, b);
    Check(new FileInfo(file).Length == length + 173, "Skip an earlier update");
    live = null;

    unit = DataIntervals.MINUTE;
    var rng = new Random(398);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => epoch.AddSeconds(rng.Next(0, 10800)).AddTicks(rng.Next(10000000)))
        .OrderBy(x => x)
        .Select(x => (time: x, trade: x.AddTicks(-rng.Next(10000000)))).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t => Expected(points.LastOrDefault(x => x.time < t.AddMinutes(1)).time)).ToArray();
    for (int n = 1; n <= all.Length; ++n)
    {
        bars = all.Take(n).Select(Bar).ToArray();
        Expect(reference[..n]);
    }
    for (int i = 0; i < all.Length; i += 5)
    {
        bars = all.Skip(i).Select(Bar).ToArray();
        Expect(reference[i..]);
    }
    bars = all.Select(Bar).ToArray();
    var clock = new Stopwatch();
    foreach (var size in new[] { 100000, 100001 })
    {
        bars = Enumerable.Range(0, size).Select(i => Bar(epoch.AddMinutes(i))).ToArray();
        long before = GC.GetAllocatedBytesForCurrentThread();
        clock.Restart();
        var output = block.Execute(security);
        clock.Stop();
        long delta = GC.GetAllocatedBytesForCurrentThread() - before;
        for (int i = 0; i < size; i++)
            Check(output[i] == reference[Math.Min(i+1, reference.Length-1)], "Long history");
        Console.WriteLine($"{size} bars, {clock.Elapsed.TotalMilliseconds:F3} ms, {delta} B");
    }
    bars = all.Select(Bar).ToArray();
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    var sw = Stopwatch.StartNew();
    for (int i = 0; i < 50; i++) block.Execute(security);
    sw.Stop();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    Console.WriteLine($"50 passes of {bars.Length} bars and {points.Length} records: {sw.Elapsed.TotalMilliseconds:F3} ms, {bytes} B including proxies.");
}
finally { File.Delete(Path.Combine(temp.FullName, "UpdateTime.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderLastUpdate.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
