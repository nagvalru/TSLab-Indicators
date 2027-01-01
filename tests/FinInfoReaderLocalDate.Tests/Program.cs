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
string symbol = "SnapshotTime";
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
var block = new FinInfoReaderLocalDate();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-SnapshotTime-");
try
{
    string file = Path.Combine(temp.FullName, "SnapshotTime.fid");
    block.DataPath = temp.FullName;
    static long Utc(DateTime time, int offset = 3) =>
        DateTime.SpecifyKind(time.AddHours(-offset), DateTimeKind.Utc).ToBinary();

    static double Expected(DateTime time) => time == default ? 0 :
        double.Parse($"{time.Ticks / 10000000}.{time.Ticks % 10000000:D7}", CultureInfo.InvariantCulture);

    void Archive(params (DateTime update, DateTime recording)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, recording) in rows)
        {
            output.Write(Utc(time, time.Year == 2012 ? 4 : 3));
            output.Write(recording == default ? DateTime.SpecifyKind(default, DateTimeKind.Utc).ToBinary()
                : Utc(recording, recording.Year == 2012 ? 4 : 3));
            output.Write(Utc(time.AddSeconds(-5))); // Last trade, separate from both clocks.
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

    var updates = new FinInfoReaderLastUpdate { DataPath = block.DataPath };
    DateTime first = epoch.AddMilliseconds(125), next = epoch.AddMilliseconds(2375);
    DateTime third = epoch.AddDays(1).AddMilliseconds(1875);
    const double a = 63932324400.375, b = 63932324402.875, c = 63932410802.125;
    Archive((first, epoch.AddMilliseconds(375)), (next, epoch.AddMilliseconds(2500)),
        (next, epoch.AddMilliseconds(2875)), (epoch.AddDays(1), epoch.AddDays(1).AddMilliseconds(250)),
        (third, third.AddMilliseconds(250)));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(x => Bar(epoch.AddSeconds(x))).ToArray();
    Expect(0, 0, a, a, b, b, b, b, b, b, 63932410800.25);
    var server = updates.Execute(security);
    Check(server[2] == 63932324400.125 && server[4] == 63932324402.375, "Provider timestamp");
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(c);
    Check(epoch.AddMilliseconds(2875).Ticks / 1e7 != b, "Full tick count loses precision");
    unit = DataIntervals.TICK;
    bars = [Bar(first.AddTicks(-1)), Bar(first), Bar(next.AddTicks(-1)), Bar(next)];
    Expect(0, a, a, b);

    // Re-read the same closed hourly bar after a delayed snapshot reaches the archive.
    unit = DataIntervals.MINUTE;
    interval = 60;
    bars = [Bar(epoch.AddHours(-1))];
    Archive();
    Expect(0);
    Archive((epoch.AddMilliseconds(-125), first));
    Expect(63932324400.125);
    Check(updates.Execute(security).Single() == 63932324399.875, "Update before close");
    interval = 1;
    foreach (var dt in new[] { -1, 0, 1 })
    {
        Archive((epoch.AddTicks(dt), first));
        bars = [Bar(epoch.AddMinutes(-1)), Bar(epoch)];
        Expect(dt == -1 ? 63932324400.125 : 0, 63932324400.125);
        unit = DataIntervals.TICK;
        bars = [Bar(epoch)];
        Expect(dt <= 0 ? 63932324400.125 : 0);
        unit = DataIntervals.MINUTE;
    }
    unit = DataIntervals.SECONDS;
    DateTime winter = new(2012, 12, 10, 8, 15, 5), before2000 = new(1999, 12, 31, 23, 59, 59);
    Archive((before2000, before2000.AddMilliseconds(250)), (winter, winter.AddMilliseconds(500)),
        (epoch, epoch.AddDays(1)), (first, epoch.AddSeconds(-3)), (next, default));
    bars = [Bar(before2000), Bar(winter), Bar(epoch), Bar(next)];
    Expect(Expected(before2000.AddMilliseconds(250)), Expected(winter.AddMilliseconds(500)), 63932324397, 0);
    Archive((epoch, epoch.Date.AddDays(1).AddMilliseconds(125)));
    bars = [Bar(epoch)];
    Expect(Expected(epoch.Date.AddDays(1).AddMilliseconds(125)));
    foreach (var (ticks, expected) in new[] { (-39, Math.BitDecrement(a)), (38, a), (39, Math.BitIncrement(a)) })
    {
        Archive((first, epoch.AddMilliseconds(375).AddTicks(ticks)));
        Expect(expected);
    }

    foreach (byte version in new byte[] { 1, 2, 3 })
    {
        File.WriteAllBytes(file, [version]);
        Invalid();
    }
    File.WriteAllBytes(file, [4, 1]);
    Invalid();
    Archive((first, default));
    Expect(0);
    var data = File.ReadAllBytes(file);
    BitConverter.GetBytes(0L).CopyTo(data, 9);
    File.WriteAllBytes(file, data);
    Expect(0);
    BitConverter.GetBytes(first.ToBinary()).CopyTo(data, 9);
    File.WriteAllBytes(file, data);
    Invalid();
    File.Delete(file);

    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    live = new FinInfo { LastUpdate = first, LastPrice = 108.5 };
    DateTime start = DateTime.UtcNow;
    var captured = block.Execute(security);
    DateTime end = DateTime.UtcNow;
    long length = new FileInfo(file).Length;
    var bytes0 = File.ReadAllBytes(file);
    var recording = DateTime.FromBinary(BitConverter.ToInt64(bytes0, 9));
    Check(length == 174 && BitConverter.ToInt64(bytes0, 1) == Utc(first), "Update timestamp");
    Check(recording.Kind == DateTimeKind.Utc && start <= recording && recording <= end, "Capture clock");
    var zone = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");
    double saved = Expected(TimeZoneInfo.ConvertTimeFromUtc(recording, zone));
    Check(captured.All(x => x == saved), "Actual recording time");
    live = new FinInfo { LastUpdate = epoch.AddSeconds(1), LastPrice = 108.5 };
    Expect(saved, saved, saved);
    Check(bytes0.SequenceEqual(File.ReadAllBytes(file)), "Skip a change to the timestamp alone");
    live = new FinInfo { LastUpdate = next, LastPrice = 108.75 };
    double[] latest = new double[8];
    Parallel.For(0, 8, i => latest[i] = block.Execute(security)[2]);
    var second = DateTime.FromBinary(BitConverter.ToInt64(File.ReadAllBytes(file), 182));
    var last = Expected(TimeZoneInfo.ConvertTimeFromUtc(second, zone));
    Check(latest.All(x => x == last), "Readers see the same capture");
    Expect(saved, saved, last);
    Check(new FileInfo(file).Length == length + 173, "Only one price update");
    live = null;

    unit = DataIntervals.MINUTE;
    var rng = new Random(399);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => epoch.AddSeconds(rng.Next(0, 10800)).AddTicks(rng.Next(10000000)))
        .OrderBy(x => x)
        .Select(x => (time: x, stamp: x.AddTicks(rng.Next(10000000)))).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t => Expected(points.LastOrDefault(x => x.time < t.AddMinutes(1)).stamp)).ToArray();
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
finally { File.Delete(Path.Combine(temp.FullName, "SnapshotTime.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderLocalDate.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
