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
string symbol = "DeltaChange";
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
var block = new FinInfoReaderDeltaSqtyMoment();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
Check(block.Period == 1, "Default period");
foreach (int invalid in new[] { int.MinValue, -1, 0, 11, int.MaxValue })
{
    block.Period = invalid;
    try { block.Execute(security); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException e) { Check(e.ParamName == "Period", "Invalid period"); }
}
block.Period = 1;
var temp = Directory.CreateTempSubdirectory("TT-FI-DeltaChange-");
try
{
    string file = Path.Combine(temp.FullName, "DeltaChange.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, float delta)[] rows) =>
        WritePairs(rows.Select(x => (x.time, Math.Max(x.delta, 0), Math.Max(-x.delta, 0))).ToArray());
    void WritePairs(params (DateTime time, float buySqty, float sellSqty)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, buySqty, sellSqty) in rows)
        {
            // Fixed UTC+3 for the test period, independent of the writer.
            output.Write(DateTime.SpecifyKind(time.AddHours(-3), DateTimeKind.Utc).ToBinary());
            output.Write(new byte[16]);
            output.Write(107.25f); // Ask price (offset 24)
            output.Write(99.75f); // Average price
            output.Write(99f); // Bid price
            output.Write(11f); // BuyCount (offset 36)
            output.Write(12500f); // Buyer margin (offset 40)
            output.Write(buySqty); // BuySqty (offset 44)
            output.Write(12.5f); // Change (offset 48)
            output.Write(1.25f); // ChangePercent (offset 52)
            output.Write(102.5f); // ClosePrice (offset 56)
            output.Write(140.25f); // HighBid (offset 60)
            output.Write(new byte[45]);
            output.Write(14f); // SellCount (offset 109)
            output.Write(14200f); // Seller margin (offset 113)
            output.Write(sellSqty); // SellSqty (offset 117)
            output.Write(new byte[20]);
            output.Write(3.75f); // Best ask size (offset 141)
            output.Write(5f); // Best bid size
            output.Write(new byte[16]);
            output.Write(1200f); // AllAskVolume
            output.Write(21f); // AllBidVolume
        }
    }
    void Expect(params double[] deltas)
    {
        var actual = block.Execute(security);
        Check(actual.Count == deltas.Length, "Bar count");
        var history = new Queue<double>();
        for (int i = 0; i < actual.Count; i++)
        {
            double baseline = history.Count == 0 ? deltas[i] : history.Peek();
            double change = deltas[i] - baseline;
            Check(change == actual[i], $"At {i} expected {change}, got {actual[i]}");
            if (history.Count == block.Period) history.Dequeue();
            history.Enqueue(deltas[i]);
        }
    }
    bars = [Bar(epoch.AddSeconds(3))];
    Expect(0);
    Check(!File.Exists(file), "Missing file");
    File.WriteAllBytes(file, []);
    Expect(0);
    Archive();
    Expect(0);
    WritePairs((epoch, 13, 2), (epoch.AddSeconds(2), 40, 28));
    Expect(12);
    var buy = new FinInfoReaderBuySqty { DataPath = block.DataPath };
    Check(buy.Execute(security).Single() == 40, "Buy side volume");
    var counts = new FinInfoReaderDeltaCount { DataPath = block.DataPath };
    Check(counts.Execute(security).Single() == -3, "Order counts are separate");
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
    WritePairs((epoch, 371, 890), (epoch.AddSeconds(2), 500, 450), (epoch.AddSeconds(2), 725, 225),
        (epoch.AddDays(1), 360, 360), (epoch.AddDays(1).AddSeconds(1), 225, 450));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, -519, -519, 500, 500, 500, 500, 500, 500, 0);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(-225);
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    WritePairs((epoch, 11, MathF.BitIncrement(11)), (epoch.AddSeconds(1), 11, 11),
        (epoch.AddSeconds(2), MathF.BitIncrement(11), 11));
    Expect(-1.0 / 1048576, 0, 1.0 / 1048576);
    WritePairs((epoch, 33554432, 1), (epoch.AddSeconds(1), 1, 33554432), (epoch.AddSeconds(2), 120, 120));
    Expect(33554431, -33554431, 0);
    WritePairs((epoch, 371, 890), (epoch.AddSeconds(1), 725, 225), (epoch.AddSeconds(2), 750, 250));
    Check(block.Execute(security).SequenceEqual(new double[] { 0, 1019, 0 }), "Period 1, unchanged delta");
    block.Period = 2;
    Check(block.Execute(security).SequenceEqual(new double[] { 0, 1019, 1019 }), "Period 2, first-bar baseline");
    block.Period = 10;
    Check(block.Execute(security).SequenceEqual(new double[] { 0, 1019, 1019 }), "Period exceeds history");
    bars = [bars[1], bars[2]];
    Expect(500, 500);
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    block.Period = 1;
    Archive((epoch, -100), (epoch.AddSeconds(1), 0.01f), (epoch.AddSeconds(2), 125.5f));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    Expect(-100, (double)0.01f, 125.5);
    Archive((epoch, -float.Epsilon), (epoch.AddSeconds(1), 0), (epoch.AddSeconds(2), float.Epsilon));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    Expect(-float.Epsilon, 0, float.Epsilon);
    bars = [Bar(epoch.AddSeconds(3))];
    Archive((epoch, 23), (epoch.AddSeconds(2), 23), (epoch.AddSeconds(2), 24));
    Expect(24);
    bars = [bars[0], Bar(epoch.AddSeconds(4))];
    Expect(24, 24);
    WritePairs((epoch, 13, 2), (epoch.AddSeconds(2), 40, 28));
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
    symbol = "DeltaChange";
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
    WritePairs((epoch, float.NaN, 1));
    Invalid(File.ReadAllBytes(file));
    WritePairs((epoch, 3, float.PositiveInfinity));
    Invalid(File.ReadAllBytes(file));
    File.Delete(file);
    live = new FinInfo { LastUpdate = epoch, BuyCount = 11, SellCount = 14, BuySqty = 371, SellSqty = 15 };
    asks = [Level(101, 12), Level(102, 7)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    Expect(356, 356);
    Check(buy.Execute(security)[0] == 371 && counts.Execute(security)[0] == -3, "Independent fields");
    var snapshot = File.ReadAllBytes(file);
    Check(snapshot.Length == 174, "Readers share the same record");
    Check(BitConverter.ToSingle(snapshot, 1 + 36) == 11, "Buy count at offset 36");
    Check(BitConverter.ToSingle(snapshot, 1 + 109) == 14, "Sell count at offset 109");
    Check(BitConverter.ToSingle(snapshot, 1 + 44) == 371 && BitConverter.ToSingle(snapshot, 1 + 117) == 15,
        "Volumes have the opposite imbalance");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), BuyCount = 8 };
    Expect(356, 0);
    bids = asks = null;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), SellSqty = 7 };
    Expect(356, -7);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), BuySqty = 9 };
    Expect(356, 9);
    live = new FinInfo { LastUpdate = epoch, SellSqty = 31 };
    Expect(356, 9);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuySqty = 8, SellSqty = 8 };
    Expect(356, 9);
    live = null;
    bars = [.. bars, Bar(epoch.AddMinutes(2))];
    Expect(356, 9, 0);
    long length = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuySqty = 21, SellSqty = 15 };
    Check(buy.Execute(security)[2] == 21, "Buy volume written first");
    Expect(356, 9, 6);
    Check(new FileInfo(file).Length == length + 173, "Two readers must append only once");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuySqty = 21, SellSqty = 23, BuyCount = 11, SellCount = 4 };
    Parallel.Invoke(() => CheckPair(buy.Execute(security)[2], 21),
                    () => CheckPair(counts.Execute(security)[2], 7),
                    () => CheckPair(block.Execute(security)[2], -11));
    Check(new FileInfo(file).Length == length + 346, "Parallel readers must append only once");
    live = null;
    static void CheckPair(double actual, double expected)
    {
        if (actual != expected) throw new Exception($"Pair: {actual} instead of {expected}");
    }

    var rng = new Random(392);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), buys: rng.Next(100000) / 100f, sells: rng.Next(100000) / 100f))
        .OrderBy(x => x.time).ToArray();
    WritePairs(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t =>
    {
        var row = points.LastOrDefault(x => x.time < t.AddMinutes(1));
        return (double)row.buys - row.sells;
    }).ToArray();
    bars = all.Select(Bar).ToArray();
    for (int period = 1; period <= 10; ++period)
    {
        block.Period = period;
        Expect(reference);
        bars = all.Skip(13).Select(Bar).ToArray();
        Expect(reference[13..]);
        bars = all.Select(Bar).ToArray();
    }
    block.Period = 1;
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
            Check(output[i] == (i == 0 ? 0 : reference[Math.Min(i + 1, reference.Length - 1)]
                - reference[Math.Min(i, reference.Length - 1)]), "Long history");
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
finally { File.Delete(Path.Combine(temp.FullName, "DeltaChange.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderDeltaSqtyMoment.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
