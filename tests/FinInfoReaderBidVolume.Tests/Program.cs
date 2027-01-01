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
IQueueData Level(double price, double size)
{
    var item = DispatchProxy.Create<IQueueData, Stub>();
    ((Stub)(object)item).Read = method => method.Name switch
    {
        "get_Price" => price, "get_Quantity" => size, _ => throw new NotSupportedException(method.Name)
    };
    return item;
}
string symbol = "Orders";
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
    ((Stub)(object)b).Read = m => m.Name == "get_Date" ? date : throw new NotSupportedException(m.Name);
    return b;
}
var block = new FinInfoReaderBidVolume();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-Orders-");
try
{
    string file = Path.Combine(temp.FullName, "Orders.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, float quantity)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, quantity) in rows)
        {
            // Fixed UTC+3 for the test period, independent of the writer.
            output.Write(DateTime.SpecifyKind(time.AddHours(-3), DateTimeKind.Utc).ToBinary());
            output.Write(new byte[16]);
            output.Write(107.25f); // Ask price (offset 24)
            output.Write(99.75f); // Average price
            output.Write(99f); // Bid price
            output.Write(98765f); // A different value in BuyCount (offset 36).
            output.Write(new byte[69]);
            output.Write(234f); // SellCount
            output.Write(new byte[28]);
            output.Write(3.75f); // Best ask size (offset 141)
            output.Write(quantity); // Best bid size (offset 145)
            output.Write(new byte[16]);
            output.Write(1200f); // AllAskVolume
            output.Write(21f); // AllBidVolume
        }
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
    Archive((epoch, 11), (epoch.AddSeconds(2), 12));
    Expect(12);
    var buy = new FinInfoReaderBuyCount { DataPath = block.DataPath };
    Check(buy.Execute(security).Single() == 98765, "Buy count must be independent of best bid size");
    var sells = new FinInfoReaderSellCount { DataPath = block.DataPath };
    Check(sells.Execute(security).Single() == 234, "Sell count must be independent of best bid size");
    var askVolume = new FinInfoReaderAllAskVolume { DataPath = block.DataPath };
    Check(askVolume.Execute(security).Single() == 1200, "Independent ask side");
    var askPrice = new FinInfoReaderAsk { DataPath = block.DataPath };
    Check(askPrice.Execute(security).Single() == 107.25, "Independent ask price");
    var bidPrice = new FinInfoReaderBid { DataPath = block.DataPath };
    var bidVolume = new FinInfoReaderAllBidVolume { DataPath = block.DataPath };
    var bestAskSize = new FinInfoReaderAskVolume { DataPath = block.DataPath };
    Check(bidPrice.Execute(security).Single() == 99, "Independent bid price");
    Check(bidVolume.Execute(security).Single() == 21, "Independent bid side total");
    Check(bestAskSize.Execute(security).Single() == 3.75, "Independent size at the best ask");
    Archive((epoch, 3.5f), (epoch.AddSeconds(2), 6.25f), (epoch.AddSeconds(2), 8.75f),
        (epoch.AddDays(1), 4.125f), (epoch.AddDays(1).AddSeconds(1), 5));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, 3.5, 3.5, 8.75, 8.75, 8.75, 8.75, 8.75, 8.75, 4.125);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(5);
    bars = [Bar(epoch.AddSeconds(3))];
    Archive((epoch, 23), (epoch.AddSeconds(2), 23), (epoch.AddSeconds(2), 24));
    Expect(24);
    bars = [bars[0], Bar(epoch.AddSeconds(4))];
    Expect(24, 24);
    Archive((epoch, 11), (epoch.AddSeconds(2), 12));
    bars = [bars[0], Bar(epoch.AddSeconds(4))];
    Expect(12, 12);
    Archive((epoch, 11), (epoch.AddSeconds(2), 12), (epoch.AddSeconds(2), 17));
    Expect(17, 17);
    bars = Enumerable.Range(-2, 7).Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, 11, 11, 17, 17, 17);
    string other = Path.Combine(temp.FullName, "Other");
    block.DataPath = other;
    Expect(0, 0, 0, 0, 0, 0, 0);
    Check(!Directory.Exists(other), "No side effects when there is no update");
    block.DataPath = temp.FullName;
    symbol = "Missing";
    Expect(0, 0, 0, 0, 0, 0, 0);
    symbol = "Orders";
    Expect(0, 0, 11, 11, 17, 17, 17);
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
        Archive((edge.AddTicks(-1), 81), (edge, 82), (edge, 83));
        Expect(81, 83, 83);
        Archive((edge.AddTicks(-1), 81), (edge, 82), (edge.AddTicks(1), 84));
        Expect(81, 84, 84);
        bars = [bars[0]];
        Expect(81);
    }
    unit = DataIntervals.TICK;
    interval = 200;
    bars = [Bar(epoch), Bar(epoch.AddTicks(1)), Bar(epoch.AddMilliseconds(10))];
    Archive((epoch, 5), (epoch.AddTicks(1), 6), (epoch.AddMilliseconds(11), 9));
    Expect(5, 6, 6);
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
    Archive((epoch, float.NaN));
    Invalid(File.ReadAllBytes(file));
    File.Delete(file);
    live = new FinInfo { LastUpdate = epoch, SellCount = 8, BuyCount = 50, Ask = 104, Bid = 99 };
    asks = [Level(101, 12), Level(102, 7), Level(103, 14)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    Expect(5, 5);
    Check(bidPrice.Execute(security)[0] == 100, "Best bid price");
    Check(bidVolume.Execute(security)[0] == 21, "Sum of all visible bid sizes");
    Check(bestAskSize.Execute(security)[0] == 12, "Size on the opposite side");
    var snapshot = File.ReadAllBytes(file);
    Check(BitConverter.ToSingle(snapshot, 1 + 153) == 99, "Price of the first largest bid");
    Check(BitConverter.ToSingle(snapshot, 1 + 161) == 8, "Maximum bid size");
    Check(askPrice.Execute(security).SequenceEqual(new double[] { 101, 101 }), "Price on the best sell level");
    Check(askVolume.Execute(security).SequenceEqual(new double[] { 33, 33 }), "Independent ask volume");
    Check(sells.Execute(security).SequenceEqual(new double[] { 8, 8 }), "Independent sell count");
    Check(buy.Execute(security).SequenceEqual(new double[] { 50, 50 }), "Independent buy count");
    Check(new FileInfo(file).Length == 174, "Eight readers, one snapshot");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Bid = 97 };
    bids = [Level(99.25, 1.5), Level(98, 300)];
    Expect(5, 1.5);
    bids = [Level(99.25, 1.5), Level(98, 500)];
    Expect(5, 1.5);
    Check(bidVolume.Execute(security)[1] == 501.5, "A larger second level affects only the total");
    bids = [];
    Expect(5, 0);
    Check(bidPrice.Execute(security)[1] == 97, "Price available without buy levels");
    bids = null;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Bid = 99.1, BuySqty = 27 };
    Expect(5, 0);
    Check(bidPrice.Execute(security)[1] == (double)99.1f, "A bid price can be supplied without any bid sizes");
    bids = [Level(100, 0.1), Level(98, 0.2)];
    Expect(5, (double)0.1f);
    live = new FinInfo { LastUpdate = epoch, Bid = 88 };
    bids = [Level(88, 88)];
    Expect(5, (double)0.1f);
    bids = null;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 90, Ask = 99 };
    Expect(5, (double)0.1f);
    live = null;
    bars = [.. bars, Bar(epoch.AddMinutes(2))];
    Expect(5, (double)0.1f, 0);
    long length = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 21, SellCount = 34, Bid = 97.25 };
    bids = [Level(97.25, 3.75), Level(96, 19)];
    Check(buy.Execute(security)[2] == 21, "Buy count written first");
    Expect(5, (double)0.1f, 3.75);
    Check(new FileInfo(file).Length == length + 173, "Two readers must append only once");
    bids = [Level(99.5, 5), Level(98, 7)];
    Parallel.Invoke(() => CheckPair(buy.Execute(security)[2], 21),
                    () => CheckPair(block.Execute(security)[2], 5));
    Check(new FileInfo(file).Length == length + 346, "Parallel readers must append only once");
    live = null;
    static void CheckPair(double actual, double expected)
    {
        if (actual != expected) throw new Exception($"Pair: {actual} instead of {expected}");
    }

    var rng = new Random(383);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), quantity: rng.Next(0, 100000) / 100f))
        .OrderBy(x => x.time).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t => (double)points.LastOrDefault(x => x.time < t.AddMinutes(1)).quantity).ToArray();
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
finally { File.Delete(Path.Combine(temp.FullName, "Orders.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderBidVolume.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
