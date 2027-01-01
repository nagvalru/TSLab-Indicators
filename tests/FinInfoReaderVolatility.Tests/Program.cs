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
string symbol = "ArchivedVol";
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
    ((Stub)(object)b).Read = m => m.Name switch { "get_Date" => date, "get_Open" => 222.25, "get_Close" => 222.5, "get_Volume" => 456.0, _ => throw new NotSupportedException(m.Name) };
    return b;
}
var block = new FinInfoReaderVolatility();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-ArchivedVol-");
try
{
    string file = Path.Combine(temp.FullName, "ArchivedVol.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, float volatility)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, volatility) in rows)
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
            output.Write(110.25f); // HighBid (offset 60)
            output.Write((byte)(time.Second % 2)); // Trading flag (offset 64)
            output.Write(101.875f); // LastPrice (offset 65)
            output.Write(99.5f); // LowOffer (offset 69)
            output.Write(105.25f); // MaxDeal (offset 73)
            output.Write(97.25f); // MinDeal (offset 77)
            output.Write(12357f); // NoDeal (offset 81)
            output.Write(3816f); // OpenInterest (offset 85)
            output.Write(102.5f); // OpenPrice (offset 89)
            output.Write(95.75f); // PrevPrice (offset 93)
            output.Write(-0.5f); // Price2PrevAvg (offset 97)
            output.Write(121.5f); // PriceMax (offset 101)
            output.Write(85.25f); // PriceMin (offset 105)
            output.Write(234f); // SellCount
            output.Write(14200.25f); // SellDeposit (offset 113)
            output.Write(890f); // SellSqty (offset 117)
            output.Write(12.5f); // StepPrice (offset 121)
            output.Write(359f); // SumQty (offset 125)
            output.Write(72940.75f); // SumVolume (offset 129)
            output.Write(45.75f); // TheoreticalPrice (offset 133)
            output.Write(volatility); // Volatility (offset 137)
            output.Write(3.75f); // Best ask size (offset 141)
            output.Write(5f); // Best bid size
            output.Write(107.75f); // PriceOfHiAskVolume (offset 149)
            output.Write(99f); // PriceOfHiBidVolume (offset 153)
            output.Write(35f); // VolumeOfHiAskVolume
            output.Write(17f); // VolumeOfHiBidVolume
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
    Check(buy.Execute(security).Single() == 98765, "Buy count must be independent of Volatility");
    var sells = new FinInfoReaderSellCount { DataPath = block.DataPath };
    Check(sells.Execute(security).Single() == 234, "Sell count must be independent of Volatility");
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
    var largestAsk = new FinInfoReaderPriceOfHiAskVolume { DataPath = block.DataPath };
    var bestBidSize = new FinInfoReaderBidVolume { DataPath = block.DataPath };
    Check(largestAsk.Execute(security).Single() == 107.75 && block.Execute(security).Single() == 12, "Volatility is independent of quote levels");
    var buyerMargin = new FinInfoReaderBuyDeposit { DataPath = block.DataPath };
    Check(buyerMargin.Execute(security).Single() == 12500, "BuyDeposit at offset 40");
    var sellSize = new FinInfoReaderSellSqty { DataPath = block.DataPath };
    Check(sellSize.Execute(security).Single() == 890, "SellSqty at offset 117");
    var tickCost = new FinInfoReaderStepPrice { DataPath = block.DataPath };
    Check(tickCost.Execute(security).Single() == 12.5, "StepPrice at offset 121");
    var units = new FinInfoReaderSumQty { DataPath = block.DataPath };
    Check(units.Execute(security).Single() == 359, "SumQty at offset 125");
    var money = new FinInfoReaderSumVolume { DataPath = block.DataPath };
    Check(money.Execute(security).Single() == 72940.75, "SumVolume at offset 129");
    var optionPrice = new FinInfoReaderTheoreticPrice { DataPath = block.DataPath };
    Check(optionPrice.Execute(security).Single() == 45.75, "TheoreticalPrice at offset 133");
    var buySize = new FinInfoReaderBuySqty { DataPath = block.DataPath };
    var sellerMargin = new FinInfoReaderSellDeposit { DataPath = block.DataPath };
    Check(buySize.Execute(security).Single() == 371, "Buy volume at offset 44");
    Check(sellerMargin.Execute(security).Single() == 14200.25, "SellDeposit at offset 113");
    Check(bestBidSize.Execute(security).Single() == 5, "Best bid size at offset 145");
    var close = new FinInfoReaderClosePrice { DataPath = block.DataPath };
    Check(close.Execute(security).Single() == 102.75, "ClosePrice differs from Volatility");
    Archive((epoch, 0.125f), (epoch.AddSeconds(2), 0.25f), (epoch.AddSeconds(2), 0.375f),
        (epoch.AddDays(1), 0.5f), (epoch.AddDays(1).AddSeconds(1), 0.625f));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, 0.125, 0.125, 0.375, 0.375, 0.375, 0.375, 0.375, 0.375, 0.5);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(0.625);
    var relative = new FinInfoReaderPrice2PrevAvg { DataPath = block.DataPath };
    Check(relative.Execute(security).Single() == -0.5, "Adjacent field at offset 97");
    var previous = new FinInfoReaderPrevPrice { DataPath = block.DataPath };
    Check(previous.Execute(security).Single() == 95.75, "Adjacent price field at offset 93");
    var sessionOpen = new FinInfoReaderOpenPrice { DataPath = block.DataPath };
    Check(sessionOpen.Execute(security).Single() == 102.5, "Adjacent opening price at offset 89");
    var oi = new FinInfoReaderOpenInterest { DataPath = block.DataPath };
    Check(oi.Execute(security).Single() == 3816, "Adjacent open interest at offset 85");
    var count = new FinInfoReaderNoDeal { DataPath = block.DataPath };
    Check(count.Execute(security).Single() == 12357, "Adjacent daily trade count at offset 81");
    var sessionLow = new FinInfoReaderMinDeal { DataPath = block.DataPath };
    Check(sessionLow.Execute(security).Single() == 97.25, "Adjacent MinDeal at offset 77");
    var upper = new FinInfoReaderPriceMax { DataPath = block.DataPath };
    var sessionHigh = new FinInfoReaderMaxDeal { DataPath = block.DataPath };
    Check(upper.Execute(security).Single() == 121.5, "PriceMax at offset 101 is independent of Volatility");
    Check(sessionHigh.Execute(security).Single() == 105.25, "Independent maximum at offset 73");
    var offer = new FinInfoReaderLowOffer { DataPath = block.DataPath };
    Check(offer.Execute(security).Single() == 99.5, "Independent minimum ask at offset 69");
    var lastTrade = new FinInfoReaderLastPrice { DataPath = block.DataPath };
    Check(lastTrade.Execute(security).Single() == 101.875, "Adjacent last price");
    Check(askPrice.Execute(security).Single() == 107.25, "Current ask is independent of Volatility");
    var flag = new FinInfoReaderIsTradingEnabled { DataPath = block.DataPath };
    var high = new FinInfoReaderHighBid { DataPath = block.DataPath };
    Check(flag.Execute(security).Single(), "Trading flag at offset 64");
    Check(high.Execute(security).Single() == 110.25, "Independent high bid");
    Archive((epoch, 0.375f), (epoch.AddSeconds(1), 1.25f));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1))];
    Expect(0.375, 1.25);
    Check(block.Execute(security)[1] * 100 == 125, "Fractions above one represent volatility above 100%");
    Archive((epoch, 0.625f), (epoch.AddSeconds(1), 0.625f));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1))];
    Check(flag.Execute(security).SequenceEqual(new[] { false, true }), "Both flag values");
    Expect(0.625, 0.625);
    Archive((epoch, MathF.BitDecrement(100)), (epoch.AddSeconds(1), 100),
        (epoch.AddSeconds(2), MathF.BitIncrement(100)));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1)), Bar(epoch.AddSeconds(2))];
    Expect(MathF.BitDecrement(100), 100, MathF.BitIncrement(100));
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
    symbol = "ArchivedVol";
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
    unit = DataIntervals.MINUTE;
    interval = 1;
    bars = [Bar(epoch.Date.AddDays(1).AddMinutes(-1)), Bar(epoch.Date.AddDays(1)), Bar(epoch.Date.AddDays(1).AddMinutes(1))];
    Archive((epoch, 0.375f), (epoch.Date.AddDays(1).AddMinutes(1), 0.5f));
    Expect(0.375, 0.375, 0.5);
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
    // Verify the exact on-disk values independently of conversion in the reader.
    foreach (var (providerValue, storedValue) in new (double, double)[]
    {
        (0.1, 0.10000000149011612), (-0.1, -0.10000000149011612), (98.1, 98.09999847412109375), (98.125, 98.125), (98.15, 98.15000152587890625),
        (16_777_215, 16_777_215), (16_777_216, 16_777_216), (16_777_217, 16_777_216),
        (16_777_218, 16_777_218), (16_777_219, 16_777_220)
    })
    {
        live = new FinInfo { LastUpdate = epoch, BuyDeposit = 12500, Volatility = providerValue };
        Check(buyerMargin.Execute(security)[0] == 12500, "Buyer margin remains distinct during rounding");
        Expect(storedValue, storedValue);
        Check(BitConverter.ToSingle(File.ReadAllBytes(file), 1 + 137) == storedValue, "Volatility uses single precision");
        File.Delete(file);
    }
    live = new FinInfo { LastUpdate = epoch, Volatility = 0.375, SellSqty = 890, StepPrice = 12.5, SumQty = 359, SumVolume = 72940.75, TheoreticalPrice = 45.75, LastPrice = 44.25, NoDeal = 15, IsTradingEnabled = true };
    asks = [Level(101, 12), Level(102, 7), Level(103, 14)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    Expect(0.375, 0.375);
    Check(sellSize.Execute(security)[0] == 890 && flag.Execute(security)[0], "Separate sell quantity and trading state");
    Check(count.Execute(security)[0] == 15 && tickCost.Execute(security)[0] == 12.5, "Trade count and tick value stay distinct");
    Check(bars[0].Volume == 456 && block.Execute(security)[0] == 0.375, "The bar volume is a separate field");
    Check(units.Execute(security)[0] == 359 && money.Execute(security)[0] == 72940.75, "Quantity and turnover remain distinct");
    Check(lastTrade.Execute(security)[0] == 44.25 && optionPrice.Execute(security)[0] == 45.75, "Last trade and theoretical value are independent");
    Check(block.Execute(security)[0] == 0.375 && block.Execute(security)[0] * 100 == 37.5, "Volatility is a fraction");
    var snapshot = File.ReadAllBytes(file);
    Check(snapshot.Length == 174, "Readers share the same record");
    Check(BitConverter.ToSingle(snapshot, 1 + 129) == 72940.75 && BitConverter.ToSingle(snapshot, 1 + 133) == 45.75 &&
          BitConverter.ToSingle(snapshot, 1 + 137) == 0.375 && BitConverter.ToSingle(snapshot, 1 + 141) == 12, "v4 record layout");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), SellSqty = 890, StepPrice = 12.5, SumQty = 359, SumVolume = 72940.75, TheoreticalPrice = 45.75, LastPrice = 44.25, NoDeal = 15 };
    Expect(0.375, 0);
    Check(askVolume.Execute(security)[1] == 33 && optionPrice.Execute(security)[1] == 45.75, "Price and quotes available when volatility is missing");
    Check(block.Execute(security)[1] == 0, "Do not infer volatility from quotes or prices");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Volatility = 0, SellSqty = 890, StepPrice = 12.5, SumQty = 359, SumVolume = 72940.75, TheoreticalPrice = 45.75, LastPrice = 44.25, NoDeal = 15 };
    Expect(0.375, 0);
    asks = bids = null;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Volatility = 0.625, SellSqty = 890, StepPrice = 12.5, SumQty = 359, SumVolume = 72940.75, TheoreticalPrice = 45.75, LastPrice = 44.25, NoDeal = 15, IsTradingEnabled = false };
    Expect(0.375, 0.625);
    Check(!flag.Execute(security)[1], "A trading flag of false does not hide reported volatility");
    long same = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Volatility = 0.5, SellSqty = 890, StepPrice = 12.5, SumQty = 359, SumVolume = 72940.75, TheoreticalPrice = 45.75, LastPrice = 44.25, NoDeal = 15, IsTradingEnabled = false };
    Expect(0.375, 0.5);
    Check(new FileInfo(file).Length == same + 173, "A change to Volatility alone is recorded");
    live = new FinInfo { LastUpdate = epoch, Volatility = 100 };
    Expect(0.375, 0.5);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 90, BuySqty = 360 };
    Expect(0.375, 0.5);
    live = null;
    bars = [.. bars, Bar(epoch.AddMinutes(2))];
    Expect(0.375, 0.5, 0);
    long length = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 21, SellSqty = 890, Volatility = 0.125 };
    Check(buy.Execute(security)[2] == 21, "Buy count written first");
    Expect(0.375, 0.5, 0.125);
    Check(new FileInfo(file).Length == length + 173, "Two readers must append only once");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 21, SellSqty = 890, Volatility = 0.375 };
    Parallel.Invoke(() => CheckPair(sellSize.Execute(security)[2], 890),
                    () => CheckPair(block.Execute(security)[2], 0.375));
    Check(new FileInfo(file).Length == length + 346, "Parallel readers must append only once");
    live = null;
    static void CheckPair(double actual, double expected)
    {
        if (actual != expected) throw new Exception($"Pair: {actual} instead of {expected}");
    }

    var rng = new Random(418);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), volatility: rng.Next(-100000, 100001) / 100f))
        .OrderBy(x => x.time).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t => (double)points.LastOrDefault(x => x.time < t.AddMinutes(1)).volatility).ToArray();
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
finally { File.Delete(Path.Combine(temp.FullName, "ArchivedVol.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderVolatility.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
