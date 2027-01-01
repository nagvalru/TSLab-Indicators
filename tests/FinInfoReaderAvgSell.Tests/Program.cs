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
var block = new FinInfoReaderAvgSell();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-Orders-");
try
{
    string file = Path.Combine(temp.FullName, "Orders.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, float quantity)[] rows) =>
        Pairs(rows.Select(r => (r.time, r.quantity * 4, 4f)).ToArray());
    void Pairs(params (DateTime time, float quantity, float count)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, quantity, count) in rows)
        {
            // Fixed UTC+3 for the test period, independent of the writer.
            output.Write(DateTime.SpecifyKind(time.AddHours(-3), DateTimeKind.Utc).ToBinary());
            output.Write(new byte[16]);
            output.Write(107.25f); // Ask price (offset 24)
            output.Write(99.75f); // Average price
            output.Write(99f); // Bid price
            output.Write(234f); // BuyCount
            output.Write(new byte[69]);
            output.Write(count); // SellCount (offset 109)
            output.Write(137f); // SellDeposit
            output.Write(quantity); // SellSqty (offset 117)
            output.Write(new byte[20]);
            output.Write(42f); // Best ask size (offset 141)
            output.Write(3.75f); // Best bid size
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
    Check(buy.Execute(security).Single() == 234, "Buy count must be independent of average size");
    var sells = new FinInfoReaderSellCount { DataPath = block.DataPath };
    Check(sells.Execute(security).Single() == 4, "Sell count must be independent of average size");
    var askVolume = new FinInfoReaderAllAskVolume { DataPath = block.DataPath };
    Check(askVolume.Execute(security).Single() == 1200, "Visible ask total differs from SellSqty");
    var askPrice = new FinInfoReaderAsk { DataPath = block.DataPath };
    Check(askPrice.Execute(security).Single() == 107.25, "Independent ask price");
    var bidVolume = new FinInfoReaderAllBidVolume { DataPath = block.DataPath };
    var total = new FinInfoReaderAllDomVolume { DataPath = block.DataPath };
    Check(bidVolume.Execute(security).Single() == 21, "Independent bid side");
    Check(total.Execute(security).Single() == 1221, "Sum mode remains independent");
    Pairs((epoch, 28, 0));
    Expect(0);
    Pairs((epoch, 10, 3));
    Expect(10d / 3);
    Pairs((epoch, 0.1f, 3));
    Expect((double)0.1f / 3);
    Pairs((epoch, 14, 4), (epoch.AddSeconds(2), 28, 0), (epoch.AddSeconds(2), 35, 4),
        (epoch.AddDays(1), 10, 3), (epoch.AddDays(1).AddSeconds(1), 60, 5));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, 3.5, 3.5, 8.75, 8.75, 8.75, 8.75, 8.75, 8.75, 10d / 3);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(12);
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
    Pairs((epoch, 2, float.PositiveInfinity));
    Invalid(File.ReadAllBytes(file));
    Pairs((epoch, float.NaN, 0));
    Invalid(File.ReadAllBytes(file));
    File.Delete(file);
    live = new FinInfo { LastUpdate = epoch, BuyCount = 8, SellCount = 50, SellSqty = 600, Ask = 104, Bid = 99 };
    asks = [Level(101, 12), Level(102, 7), Level(103, 14)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    Expect(12, 12);
    Check(askPrice.Execute(security).SequenceEqual(new double[] { 101, 101 }), "Price on the best sell level");
    Check(askVolume.Execute(security).SequenceEqual(new double[] { 33, 33 }), "Independent ask volume");
    Check(sells.Execute(security).SequenceEqual(new double[] { 50, 50 }), "Independent sell count");
    Check(buy.Execute(security).SequenceEqual(new double[] { 8, 8 }), "Independent buy count");
    Check(bidVolume.Execute(security)[1] == 21, "Visible buy orders");
    Check(total.Execute(security)[1] == 54, "Sum of visible orders");
    Check(new FileInfo(file).Length == 174, "Seven readers, one snapshot");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), SellSqty = 10, SellCount = 3 };
    Expect(12, 10d / 3);
    asks = [Level(101, 8), Level(102, 500)];
    Expect(12, 10d / 3);
    Check(askVolume.Execute(security)[1] == 508, "Order book updated independently");
    asks = null;
    Expect(12, 10d / 3);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), SellSqty = 28, SellCount = 0 };
    Expect(12, 0);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), SellSqty = 28, SellCount = 8 };
    Expect(12, 3.5);
    live = new FinInfo { LastUpdate = epoch, SellSqty = 15, SellCount = 1 };
    Expect(12, 3.5);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), SellCount = 90, Bid = 99 };
    Expect(12, 3.5);
    live = null;
    bars = [.. bars, Bar(epoch.AddMinutes(2))];
    Expect(12, 3.5, 0);
    long length = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), SellCount = 21, SellSqty = 63 };
    Check(sells.Execute(security)[2] == 21, "Sell count written first");
    Expect(12, 3.5, 3);
    Check(new FileInfo(file).Length == length + 173, "Two readers must append only once");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), SellCount = 21, SellSqty = 105 };
    Parallel.Invoke(() => CheckPair(sells.Execute(security)[2], 21),
                    () => CheckPair(block.Execute(security)[2], 5));
    Check(new FileInfo(file).Length == length + 346, "Parallel readers must append only once");
    live = null;
    static void CheckPair(double actual, double expected)
    {
        if (actual != expected) throw new Exception($"Pair: {actual} instead of {expected}");
    }

    var rng = new Random(381);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), quantity: rng.Next(0, 100000) / 100f, count: (float)rng.Next(0, 60)))
        .OrderBy(x => x.time).ToArray();
    Pairs(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t =>
    {
        var row = points.LastOrDefault(x => x.time < t.AddMinutes(1));
        return row.count == 0 ? 0 : (double)row.quantity / row.count;
    }).ToArray();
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
Console.WriteLine($"FinInfoReaderAvgSell.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
