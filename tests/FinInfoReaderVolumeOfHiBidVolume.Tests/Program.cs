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
string symbol = "MaxBidSize";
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
var block = new FinInfoReaderVolumeOfHiBidVolume();
Check(block.DataPath == @"C:\Data", "Default folder");
Check(block.Execute(security).Count == 0, "Empty series");
var temp = Directory.CreateTempSubdirectory("TT-FI-MaxBidSize-");
try
{
    string file = Path.Combine(temp.FullName, "MaxBidSize.fid");
    block.DataPath = temp.FullName;
    void Archive(params (DateTime time, float maxBidSize)[] rows)
    {
        using var output = new BinaryWriter(File.Create(file));
        output.Write((byte)4);
        foreach (var (time, maxBidSize) in rows)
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
            output.Write(14200f); // Seller margin (offset 113)
            output.Write(890f); // SellSqty
            output.Write(new byte[20]);
            output.Write(3.75f); // Best ask size (offset 141)
            output.Write(5f); // Best bid size
            output.Write(107.75f); // PriceOfHiAskVolume
            output.Write(98.75f); // PriceOfHiBidVolume
            output.Write(29f); // VolumeOfHiAskVolume
            output.Write(maxBidSize); // VolumeOfHiBidVolume (offset 161)
            output.Write(1200f); // AllAskVolume
            output.Write(42f); // AllBidVolume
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
    Check(buy.Execute(security).Single() == 98765, "Buy count must be independent of VolumeOfHiBidVolume");
    var sells = new FinInfoReaderSellCount { DataPath = block.DataPath };
    Check(sells.Execute(security).Single() == 234, "Sell count must be independent of VolumeOfHiBidVolume");
    var askVolume = new FinInfoReaderAllAskVolume { DataPath = block.DataPath };
    Check(askVolume.Execute(security).Single() == 1200, "Independent ask side");
    var askPrice = new FinInfoReaderAsk { DataPath = block.DataPath };
    Check(askPrice.Execute(security).Single() == 107.25, "Independent ask price");
    var bidPrice = new FinInfoReaderBid { DataPath = block.DataPath };
    var bidVolume = new FinInfoReaderAllBidVolume { DataPath = block.DataPath };
    var bestAskSize = new FinInfoReaderAskVolume { DataPath = block.DataPath };
    Check(bidPrice.Execute(security).Single() == 99, "Independent bid price");
    Check(bidVolume.Execute(security).Single() == 42, "Independent bid side total");
    Check(bestAskSize.Execute(security).Single() == 3.75, "Independent size at the best ask");
    var bestBidSize = new FinInfoReaderBidVolume { DataPath = block.DataPath };
    var maxAsk = new FinInfoReaderVolumeOfHiAskVolume { DataPath = block.DataPath };
    Check(maxAsk.Execute(security).Single() == 29, "The largest ask is a separate field");
    var close = new FinInfoReaderClosePrice { DataPath = block.DataPath };
    Check(close.Execute(security).Single() == 102.75, "ClosePrice differs from VolumeOfHiBidVolume");
    Archive((epoch, 11f), (epoch.AddSeconds(2), 13f), (epoch.AddSeconds(2), 16f),
        (epoch.AddDays(1), 15f), (epoch.AddDays(1).AddSeconds(1), 18f));
    bars = new[] { -2, -1, 0, 1, 2, 3, 4, 5, 6, 86399, 86400 }.Select(i => Bar(epoch.AddSeconds(i))).ToArray();
    Expect(0, 0, 11, 11, 16, 16, 16, 16, 16, 16, 15);
    bars = [Bar(epoch.AddDays(1).AddSeconds(1))];
    Expect(18);
    var levelPrice = new FinInfoReaderPriceOfHiBidVolume { DataPath = block.DataPath };
    Check(levelPrice.Execute(security).Single() == 98.75, "The price and size of a bid level are separate values");
    Check(bestBidSize.Execute(security).Single() == 5 && bidVolume.Execute(security).Single() == 42, "Other bid sizes are independent");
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
    Check(upper.Execute(security).Single() == 121.5, "PriceMax at offset 101 is independent of VolumeOfHiBidVolume");
    Check(sessionHigh.Execute(security).Single() == 105.25, "Independent maximum at offset 73");
    var offer = new FinInfoReaderLowOffer { DataPath = block.DataPath };
    Check(offer.Execute(security).Single() == 99.5, "Independent minimum ask at offset 69");
    var lastTrade = new FinInfoReaderLastPrice { DataPath = block.DataPath };
    Check(lastTrade.Execute(security).Single() == 101.875, "Adjacent last price");
    Check(askPrice.Execute(security).Single() == 107.25, "Current ask is independent of VolumeOfHiBidVolume");
    var flag = new FinInfoReaderIsTradingEnabled { DataPath = block.DataPath };
    var high = new FinInfoReaderHighBid { DataPath = block.DataPath };
    Check(flag.Execute(security).Single(), "Trading flag at offset 64");
    Check(high.Execute(security).Single() == 110.25, "Independent high bid");
    Archive((epoch, 18f), (epoch.AddSeconds(1), 18f));
    bars = [Bar(epoch), Bar(epoch.AddSeconds(1))];
    Check(flag.Execute(security).SequenceEqual(new[] { false, true }), "Both flag values");
    Expect(18, 18);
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
    symbol = "MaxBidSize";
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
    Archive((epoch, 106.5f), (epoch.Date.AddDays(1).AddMinutes(1), 107.25f));
    Expect(106.5, 106.5, 107.25);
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
        (0.1, 0.10000000149011612), (-0.1, 0), (98.1, 98.09999847412109375), (98.125, 98.125), (98.15, 98.15000152587890625),
        (16_777_215, 16_777_215), (16_777_216, 16_777_216), (16_777_217, 16_777_216),
        (16_777_218, 16_777_218), (16_777_219, 16_777_220)
    })
    {
        live = new FinInfo { LastUpdate = epoch, Bid = 110 };
        bids = [Level(105, providerValue)];
        Expect(storedValue, storedValue);
        Check(BitConverter.ToSingle(File.ReadAllBytes(file), 1 + 161) == storedValue, "VolumeOfHiBidVolume uses single precision");
        File.Delete(file);
    }
    live = new FinInfo { LastUpdate = epoch, ChangePercent = -1.25, Change = -12.5, BuySqty = 371, PrevPrice = 95.75, IsTradingEnabled = true, HighBid = 109.75, LastPrice = 101.875, LowOffer = 99.5, MaxDeal = 105.25, MinDeal = 97.25, NoDeal = 12357, OpenInterest = 3816, OpenPrice = 102.5, Price2PrevAvg = -0.5, PriceMax = 120.5, PriceMin = 83.5, Ask = 103, Bid = 100, ClosePrice = 102.75 };
    asks = [Level(101, 12), Level(102, 7), Level(103, 14)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    Expect(8, 8);
    var percent = new FinInfoReaderChangePercent { DataPath = block.DataPath };
    Check(percent.Execute(security)[0] == -1.25, "Independent percentage change");
    Check(upper.Execute(security)[0] == 120.5, "Upper price limit is independent of the order book");
    Check(sessionHigh.Execute(security)[0] == 105.25, "Maximum from a current snapshot");
    Check(bars[0].Volume == 456 && block.Execute(security)[0] == 8, "No fallback to bar volume");
    Check(bars[0].Close == 222.5, "Chart bar close is different");
    var price = new FinInfoReaderChange { DataPath = block.DataPath };
    Check(price.Execute(security)[0] == -12.5, "Absolute change from the same record");
    var volume = new FinInfoReaderBuySqty { DataPath = block.DataPath };
    Check(volume.Execute(security)[0] == 371, "Independent buy volume");
    var snapshot = File.ReadAllBytes(file);
    Check(snapshot.Length == 174, "Readers share the same record");
    Check(BitConverter.ToSingle(snapshot, 1 + 48) == -12.5, "Signed change at offset 48");
    Check(BitConverter.ToSingle(snapshot, 1 + 52) == -1.25, "Percentage change at offset 52");
    Check(BitConverter.ToSingle(snapshot, 1 + 56) == 102.75, "Close price at offset 56");
    Check(BitConverter.ToSingle(snapshot, 1 + 60) == 109.75 && snapshot[1 + 64] == 1, "HighBid and flag");
    Check(BitConverter.ToSingle(snapshot, 1 + 65) == 101.875, "Last trade price at offset 65");
    Check(BitConverter.ToSingle(snapshot, 1 + 69) == 99.5, "Independent low offer after LastPrice");
    Check(BitConverter.ToSingle(snapshot, 1 + 73) == 105.25, "MaxDeal immediately follows LowOffer");
    Check(BitConverter.ToSingle(snapshot, 1 + 77) == 97.25, "MinDeal immediately follows MaxDeal");
    Check(askPrice.Execute(security)[0] == 101, "First ask in the order book");
    Check(close.Execute(security)[0] == 102.75, "Archived close is not the chart close");
    Check(block.Execute(security)[0] == 8, "Use only VolumeOfHiBidVolume");
    Check(BitConverter.ToSingle(snapshot, 1 + 81) == 12357, "NoDeal immediately follows MinDeal");
    Check(BitConverter.ToSingle(snapshot, 1 + 85) == 3816, "Open interest immediately follows NoDeal");
    Check(sessionLow.Execute(security)[0] == 97.25, "MinDeal is a price");
    Check(BitConverter.ToSingle(snapshot, 1 + 89) == 102.5, "Open price immediately follows open interest");
    Check(count.Execute(security)[0] == 12357, "Trade count from a current snapshot");
    Check(BitConverter.ToSingle(snapshot, 1 + 93) == 95.75, "PrevPrice immediately follows OpenPrice");
    Check(oi.Execute(security)[0] == 3816, "Open interest from a current snapshot");
    Check(bars[0].Open == 222.25 && block.Execute(security)[0] == 8, "Largest bid level differs from bar open");
    Check(BitConverter.ToSingle(snapshot, 1 + 97) == -0.5, "Price2PrevAvg follows PrevPrice");
    Check(BitConverter.ToSingle(snapshot, 1 + 101) == 120.5, "PriceMax follows Price2PrevAvg");
    Check(BitConverter.ToSingle(snapshot, 1 + 105) == 83.5, "PriceMin immediately follows PriceMax");
    Check(sessionLow.Execute(security)[0] == 97.25 && relative.Execute(security)[0] == -0.5 &&
        block.Execute(security)[0] == 8, "Largest bid level differs from the session low and Price2PrevAvg");
    Check(previous.Execute(security)[0] == 95.75 && lastTrade.Execute(security)[0] == 101.875,
        "LastPrice and PrevPrice remain independent of VolumeOfHiBidVolume");
    Check(sessionOpen.Execute(security)[0] == 102.5, "Session open from a current snapshot");
    Check(bars[0].Close == 222.5 && block.Execute(security)[1] == 8, "VolumeOfHiBidVolume differs from the previous bar close");
    Check(BitConverter.ToSingle(snapshot, 1 + 153) == 99, "Price of the largest bid level");
    Check(bidPrice.Execute(security)[0] == 100, "Best bid differs from VolumeOfHiBidVolume");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Change = 1.25, ChangePercent = 100, Bid = 99, ClosePrice = 103, Ask = 102, LastPrice = 100.5, LowOffer = 99, MaxDeal = 107, HighBid = 104, MinDeal = 98, NoDeal = 1234, OpenInterest = 3720, OpenPrice = 101, PrevPrice = 95.5, Price2PrevAvg = 1.5, PriceMax = 123.25, BuyCount = 56 };
    Check(askVolume.Execute(security)[0] == 33, "Sum of all sell quantities");
    Check(bestAskSize.Execute(security)[0] == 12, "Quantity at the best ask");
    Check(BitConverter.ToSingle(snapshot, 1 + 145) == 5, "Best bid size");
    Check(BitConverter.ToSingle(snapshot, 1 + 149) == 103, "Price at the largest ask level");
    Check(BitConverter.ToSingle(snapshot, 1 + 157) == 14, "Largest ask size");
    Check(levelPrice.Execute(security)[0] == 99 && block.Execute(security)[0] == 8, "5, 8, 8 at 100, 99, 98");
    Check(bestBidSize.Execute(security)[0] == 5 && bidVolume.Execute(security)[0] == 21, "Best bid and total are independent");
    Check(maxAsk.Execute(security)[0] == 14, "Do not switch sides");
    Check(BitConverter.ToSingle(snapshot, 1 + 161) == 8, "Largest bid size");
    bids = [];
    Expect(8, 0);
    Check(bidPrice.Execute(security)[1] == 99 && askPrice.Execute(security)[1] == 101,
        "An empty buy book still has a separate FinInfo.Bid and a live ask");
    bids = asks = null;
    Expect(8, 0);
    Check(bidPrice.Execute(security)[1] == 99 && lastTrade.Execute(security)[1] == 100.5,
        "Neither fallback bid nor last trade supplies an absent bid level");
    bids = [Level(100, 0), Level(99, 0)];
    Expect(8, 0);
    bids = [Level(100, 5), Level(99, 14), Level(98, 14)];
    Expect(8, 14);
    Check(levelPrice.Execute(security)[1] == 99, "Selected bid level at provider precision");
    bids = [Level(98, 14), Level(99, 14), Level(100, 5)];
    Expect(8, 14);
    Check(levelPrice.Execute(security)[1] == 98, "Selected bid level at provider precision");
    // Compare quantities at provider precision even when they round to the same Single.
    bids = [Level(100, 14), Level(99, Math.BitIncrement(14))];
    Expect(8, 14);
    Check(levelPrice.Execute(security)[1] == 99, "Selected bid level at provider precision");
    bids = [Level(100, 14), Level(99, Math.BitDecrement(14))];
    Expect(8, 14);
    Check(levelPrice.Execute(security)[1] == 100, "Selected bid level at provider precision");
    bids = [Level(100, 14), Level(99, 14)];
    Expect(8, 14);
    Check(levelPrice.Execute(security)[1] == 100, "Selected bid level at provider precision");
    // Keep the best bid, total, price of the largest level and all other fields unchanged.
    bids = [Level(100, 5), Level(99, 8), Level(98, 20)];
    Expect(8, 20);
    long beforeResize = new FileInfo(file).Length;
    bids = [Level(100, 5), Level(99, 7), Level(98, 21)];
    Expect(8, 21);
    Check(new FileInfo(file).Length == beforeResize + 173, "A change to the maximum alone must be saved");
    Check(levelPrice.Execute(security)[1] == 98 && bestBidSize.Execute(security)[1] == 5 &&
          bidVolume.Execute(security)[1] == 33, "The maximum is independent of total, price and first level");
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Change = -3 };
    bids = [Level(105, 98.1)];
    Expect(8, (double)98.1f);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(1), Change = -4, IsTradingEnabled = true };
    Expect(8, (double)98.1f);
    live = new FinInfo { LastUpdate = epoch, Bid = 100 };
    bids = [Level(109, 12)];
    Expect(8, (double)98.1f);
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), Bid = 98, Change = 2 };
    bids = null;
    Expect(8, (double)98.1f);
    live = null;
    bars = [.. bars, Bar(epoch.AddMinutes(2))];
    Expect(8, (double)98.1f, 0);
    long length = new FileInfo(file).Length;
    live = new FinInfo { LastUpdate = epoch.AddMinutes(2), BuyCount = 21 };
    bids = [Level(108, 11)];
    Check(buy.Execute(security)[2] == 21, "Buy count written first");
    Expect(8, (double)98.1f, 11);
    Check(new FileInfo(file).Length == length + 173, "Two readers must append only once");
    bids = [Level(103.125, 22)];
    Parallel.Invoke(() => CheckPair(buy.Execute(security)[2], 21),
                    () => CheckPair(block.Execute(security)[2], 22));
    Check(new FileInfo(file).Length == length + 346, "Parallel readers must append only once");
    bids = null;
    live = null;
    static void CheckPair(double actual, double expected)
    {
        if (actual != expected) throw new Exception($"Pair: {actual} instead of {expected}");
    }

    var rng = new Random(410);
    var points = Enumerable.Range(0, 4000)
        .Select(_ => (time: epoch.AddSeconds(rng.Next(0, 10800)), maxBidSize: rng.Next(-100000, 100001) / 100f))
        .OrderBy(x => x.time).ToArray();
    Archive(points);
    var all = Enumerable.Range(-1, 200).Select(i => epoch.AddMinutes(i)).ToArray();
    double[] reference = all.Select(t => (double)points.LastOrDefault(x => x.time < t.AddMinutes(1)).maxBidSize).ToArray();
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
finally { File.Delete(Path.Combine(temp.FullName, "MaxBidSize.fid")); temp.Delete(); }
Console.WriteLine($"FinInfoReaderVolumeOfHiBidVolume.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => Read(m!);
}
