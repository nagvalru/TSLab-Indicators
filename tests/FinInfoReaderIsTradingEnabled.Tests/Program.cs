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
string symbol = "TradingEnabled";
((Stub)(object)security).Read = method => method.Name switch
{
    "get_FinInfo" => live, "get_Symbol" => symbol, "get_Bars" => bars,
    "get_Interval" => interval, "get_IntervalBase" => unit,
    "GetBuyQueue" or "GetSellQueue" => null,
    _ => throw new NotSupportedException(method.Name)
};
IDataBar Bar(DateTime date)
{
    var b = DispatchProxy.Create<IDataBar, Stub>();
    ((Stub)(object)b).Read = m => m.Name switch { "get_Date" => date, "get_Close" => 222.5, _ => throw new NotSupportedException(m.Name) };
    return b;
}
var block = new FinInfoReaderIsTradingEnabled();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-TradingEnabled-");
try
{
    string file = Path.Combine(temp.FullName, "TradingEnabled.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, bool enabled)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, enabled) in rows)
        {
            // Fixed UTC+3 for the test period, independent of the writer.
            output.Write(DateTime.SpecifyKind(time.AddHours(-3), DateTimeKind.Utc).ToBinary());
            output.Write(new byte[16]);
            output.Write(107.25f); // Ask price (offset 24)
            output.Write(99.75f); // Average price
            output.Write(99f); // Bid price
            output.Write(98765f); // A different value in BuyCount (offset 36).
            output.Write(12500f); // Buyer margin (offset 40)
            output.Write(371f); // BuySqty (offset 44)
            output.Write(12.5f); // Change (offset 48)
            output.Write(1.25f); // ChangePercent (offset 52)
            output.Write(102.75f); // ClosePrice (offset 56)
            output.Write(107.5f); // HighBid (offset 60)
            output.Write(enabled); // One byte at offset 64
            output.Write(88.25f); // LastPrice (offset 65)
            output.Write(new byte[40]);
            output.Write(234f); // SellCount
            output.Write(14200f); // Seller margin (offset 113)
            output.Write(890f); // SellSqty
            output.Write(new byte[20]);
            output.Write(3.75f); // Best ask size (offset 141)
            output.Write(5f); // Best bid size
            output.Write(new byte[16]);
            output.Write(1200f); // AllAskVolume
            output.Write(21f); // AllBidVolume
        }
    }
    void Expect(params bool[] expected)
    {
        var actual = block.Execute(security);
        Check(actual.Count == expected.Length, "Bar count");
        for (int i = 0; i < actual.Count; i++)
            Check(expected[i] == actual[i], $"At {i} expected {expected[i]}, got {actual[i]}");
    }
    bars = [Bar(epoch.AddSeconds(3))];
    Expect(false);
    Check(!File.Exists(file), "Missing file");
    File.WriteAllBytes(file, []);
    Expect(false);
    Archive();
    Expect(false);
    Archive((epoch, true), (epoch.AddSeconds(2), true), (epoch.AddSeconds(2), false),
        (epoch.AddDays(1), false), (epoch.AddDays(1).AddSeconds(1), true));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(false, false, true, true, false, false, false, false, false, false, false);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(true);
    bars = [Bar(epoch.AddSeconds(2))];
    Expect(false);
    var high = new FinInfoReaderHighBid { DataPath = block.DataPath };
    Check(high.Execute(security).Single() == 107.5, "HighBid is independent of the flag");
    symbol = "Missing";
    Expect(false);
    symbol = "TradingEnabled";
    bars = [Bar(epoch)];
    block.DataPath = Path.Combine(temp.FullName, "Other");
    Expect(false);
    Check(!Directory.Exists(block.DataPath), "Do not create a folder without updates");
    block.DataPath = temp.FullName;
    Expect(true);
    foreach (var (basis, size, duration) in new[]
    {
        (DataIntervals.SECONDS, 1, TimeSpan.FromSeconds(1)),
        (DataIntervals.MINUTE, 5, TimeSpan.FromMinutes(5)),
        (DataIntervals.MINUTE, 60, TimeSpan.FromHours(1)),
        (DataIntervals.DAYS, 1, TimeSpan.FromDays(1))
    })
    {
        unit = basis;
        interval = size;
        var edge = epoch.Date.AddDays(1);
        bars = [Bar(edge - duration), Bar(edge), Bar(edge + duration)];
        Archive((edge.AddTicks(-1), true), (edge, true), (edge, false));
        Expect(true, false, false);
        Archive((edge.AddTicks(-1), false), (edge, false), (edge.AddTicks(1), true));
        Expect(false, true, true);
        bars = [bars[0]];
        Expect(false);
    }
    unit = DataIntervals.TICK;
    interval = 200;
    bars = [Bar(epoch), Bar(epoch.AddTicks(1)), Bar(epoch.AddMilliseconds(10))];
    Archive((epoch, true), (epoch.AddTicks(1), true), (epoch.AddTicks(1), false), (epoch.AddMilliseconds(11), true));
    Expect(true, false, false);
    unit = DataIntervals.MINUTE;
    interval = 1;
    bars = [Bar(epoch), Bar(epoch.AddMinutes(1))];
    void Invalid(byte[] data)
    {
        File.WriteAllBytes(file, data);
        try { block.Execute(security); throw new Exception("Invalid archive accepted"); }
        catch (InvalidDataException) { ++checks; }
        Check(File.ReadAllBytes(file).SequenceEqual(data), "Damaged file was changed");
    }
    Invalid([3]);
    Invalid([4, 1]);
    foreach (byte invalidFlag in new byte[] { 2, 128, 255 })
    {
        Archive((epoch, true));
        byte[] bad = File.ReadAllBytes(file);
        bad[1 + 64] = invalidFlag;
        Invalid(bad);
    }
    Archive((epoch.AddSeconds(5), true), (epoch.AddSeconds(4), false));
    Invalid(File.ReadAllBytes(file));
    File.Delete(file);
    live = new FinInfo { LastUpdate = epoch, IsTradingEnabled = true, HighBid = 108.5, LastPrice = 99.25 };
    Expect(true, true);
    Expect(true, true);
    var snapshot = File.ReadAllBytes(file);
    Check(snapshot.Length == 174 && snapshot[1 + 64] == 1, "Single enabled snapshot");
    Check(BitConverter.ToSingle(snapshot, 1 + 60) == 108.5 && BitConverter.ToSingle(snapshot, 1 + 65) == 99.25,
        "Values on both sides of the trading flag");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), IsTradingEnabled = false, HighBid = 108.5, LastPrice = 99.25 };
    Expect(true, false);
    Check(high.Execute(security)[1] == 108.5, "HighBid must not depend on the trading flag");
    snapshot = File.ReadAllBytes(file);
    Check(snapshot.Length == 347 && snapshot[174 + 64] == 0, "Only the flag changed");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), IsTradingEnabled = true, HighBid = 108.5, LastPrice = 99.25 };
    Parallel.Invoke(() => Expect(true, true), () => high.Execute(security));
    Check(new FileInfo(file).Length == 520, "Same-time transition recorded once by both readers");
    live = new FinInfo { LastUpdate = epoch, IsTradingEnabled = false };
    Expect(true, true);
    Check(new FileInfo(file).Length == 520, "Out-of-order update ignored");
    live = null;
    var rng = new Random(395);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), enabled: rng.Next(2) == 1))
        .OrderBy(x => x.time).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    bool[] reference = all.Select(t => points.LastOrDefault(x => x.time < t.AddMinutes(1)).enabled).ToArray();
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
finally { File.Delete(Path.Combine(temp.FullName, "TradingEnabled.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderIsTradingEnabled.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
