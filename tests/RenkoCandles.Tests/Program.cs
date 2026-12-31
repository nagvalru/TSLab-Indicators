using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new RenkoCandles();
var start = new DateTime(2026, 12, 21, 23, 58, 0);
IDataBar Bar(int i, double o, double h, double l, double c) =>
    new DataBar(start.AddMinutes(i), o, h, l, c, 10 + i, 300 + i)
    {
        OriginalFirstIndex = 5 * i,
        OriginalLastIndex = 5 * i + 4,
        IsAdditional = i == 2,
        IsReadonly = i % 2 == 0
    };

IDataBar[] Verify(IDataBar[] bars, bool synthetic = false)
{
    var input = Feed.New(bars, synthetic);
    var raw = bars.Select(b => (b.Open, b.High, b.Low, b.Close, b.Volume, b.Interest)).ToArray();
    var output = block.Execute(input);
    Require(input != output && output.Bars.Count == bars.Length, "Output shape");
    // Check the four native price outputs attached to the same transformed security.
    var opens = new TSLab.Script.Handlers.Open().Execute(output);
    var highs = new TSLab.Script.Handlers.High().Execute(output);
    var lows = new TSLab.Script.Handlers.Low().Execute(output);
    var closes = new TSLab.Script.Handlers.Close().Execute(output);
    Require(opens.Count == bars.Length && highs.Count == bars.Length &&
            lows.Count == bars.Length && closes.Count == bars.Length, "Price series lengths");
    decimal step = (decimal)block.Range;
    decimal low = 0, high = 0;
    bool up = true;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        var v = raw[i];
        var src = bars[i];
        decimal c = (decimal)v.Close;
        if (i == 0)
        {
            low = decimal.Floor(c / step) * step;
            high = low + step;
        }
        // Independent, one brick at a time, for bounded random price changes.
        while (c - high >= step) { low = high; high += step; up = true; }
        while (low - c >= step) { high = low; low -= step; up = false; }
        Require(b.Low == (double)low && b.High == (double)high, "Bounds");
        Require(b.Open == (up ? b.Low : b.High) && b.Close == (up ? b.High : b.Low), "Direction");
        Require(opens[i] == b.Open && highs[i] == b.High &&
                lows[i] == b.Low && closes[i] == b.Close, "Price handlers");
        if (src is BidAskBar q)
        {
            Require(b is BidAskBar copy && copy.Bid == q.Bid && copy.Ask == q.Ask &&
                    copy.BidQty == q.BidQty && copy.AskQty == q.AskQty &&
                    copy.BuyCount == q.BuyCount && copy.SellCount == q.SellCount &&
                    copy.StepPrice == q.StepPrice && copy.Volatility == q.Volatility &&
                    copy.TheoreticalPrice == q.TheoreticalPrice, "Quote metadata");
        }
        Require(b.Volume == v.Volume && b.Interest == v.Interest && b.Date == src.Date, "Market data");
        Require(b.OriginalFirstIndex == src.OriginalFirstIndex && b.OriginalLastIndex == src.OriginalLastIndex
                && b.IsReadonly == src.IsReadonly && b.IsAdditional == src.IsAdditional
                && b.FirstTradeId == src.FirstTradeId, "Metadata");
        Require(b != src && (src.Open, src.High, src.Low, src.Close, src.Volume, src.Interest) == v,
                "Input unchanged");
    }
    return output.Bars.ToArray();
}


Require(block.Range == 500, "Default brick");
bool Same(IDataBar a, IDataBar b) =>
    (a.Open, a.High, a.Low, a.Close) == (b.Open, b.High, b.Low, b.Close);
var rng = new Random(337);
var sample = Enumerable.Range(0, 7500).Select(i =>
{
    double o = rng.Next(-2500, 2500) / 8d, c = o + rng.Next(-900, 900) / 8d;
    return Bar(i, o, Math.Max(o, c) + rng.Next(50), Math.Min(o, c) - rng.Next(50), c);
}).ToArray();
sample[4] = new BidAskBar(start.AddMinutes(4), 12, 15, 11, 14, 110, 341, 7)
{
    Bid = 13, Ask = 14, BidQty = 112, AskQty = 92, BuyCount = 25, SellCount = 31,
    StepPrice = 10, Volatility = 0.12, TheoreticalPrice = 13.5
};
foreach (double size in new[] { 1, 1.1, 2, 10.25, 50, 100, 500, 9999.99, 10000 })
{
    block.Range = size;
    var all = Verify(sample);
    Verify(sample[9..76], true);
    for (int k = 0; k <= 35; k++)
        Require(Verify(sample[..k]).Zip(all, Same).All(v => v), "Stable prefix");
}

IDataBar Last(double size, params double[] closes)
{
    block.Range = size;
    var data = closes.Select((c,i) => Bar(i, c, c, c, c)).ToArray();
    return block.Execute(Feed.New(data)).Bars[^1];
}
void Check(double step, double open, double close, params double[] data)
{
    var b = Last(step, data);
    Require(b.Open == open && b.Close == close, $"Expected {open}/{close}, got {b.Open}/{b.Close}");
}
Check(10, -110, -100, -103);
Check(10, -10, 0, -double.Epsilon);
Check(10, 0, 10, 0);
Check(1, 3000000001, 3000000002, 3000000001);
Check(1, -3000000000, -3000000001, 3000000001, -3000000001);
Check(10, 130, 140, 103, 145);
Check(10, 130, 140, 103, 145, 145);
Check(10, 110, 100, 103, 145, 96);
Check(2, 54, 56, 53, 56);
Check(2, 52, 50, 53, 50);
Check(2, 52, 50, 53, 50, 52);
Check(2, 52, 54, 53, 50, 54);
Check(2, 52, 50, 53, double.NaN, 50);
Check(2, 52, 54, double.NaN, 53, double.PositiveInfinity);
foreach (int sign in new[] { -1, 1 })
{
    double seed = sign > 0 ? 11 : -12.1;
    double upper = sign > 0 ? 13.2 : -9.9;
    double lower = sign > 0 ? 9.9 : -13.2;
    Check(1.1, seed, sign > 0 ? 12.1 : -11, seed, Math.BitDecrement(upper));
    Check(1.1, sign > 0 ? 12.1 : -11, upper, seed, upper);
    Check(1.1, sign > 0 ? 12.1 : -11, upper, seed, Math.BitIncrement(upper));
    Check(1.1, seed, sign > 0 ? 12.1 : -11, seed, Math.BitIncrement(lower));
    Check(1.1, seed, lower, seed, lower);
    Check(1.1, seed, lower, seed, Math.BitDecrement(lower));
}
foreach (double n in new[] { double.NaN, double.NegativeInfinity, -1, 0, Math.BitDecrement(1d), Math.BitIncrement(10000d), double.PositiveInfinity })
{
    try
    {
        Last(n, 100);
        throw new InvalidOperationException("Bad brick size accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"RenkoCandles: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    private bool synthetic;
    public static ISecurity New(IDataBar[] data, bool synthetic = false)
    {
        var instance = Create<ISecurity, Feed>();
        var feed = (Feed)(object)instance;
        feed.bars = data;
        feed.synthetic = synthetic;
        return instance;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => bars,
        "get_OpenPrices" => bars.Select(b => b.Open).ToArray(),
        "get_HighPrices" => bars.Select(b => b.High).ToArray(),
        "get_LowPrices" => bars.Select(b => b.Low).ToArray(),
        "get_ClosePrices" => bars.Select(b => b.Close).ToArray(),
        "get_Symbol" => "Source",
        "get_IntervalInstance" => default(Interval),
        "CloneAndReplaceBars" when synthetic => throw new NotSupportedException(),
        "CloneAndReplaceBars" => New(((IEnumerable<IDataBar>)args![0]!).ToArray()),
        _ => throw new NotSupportedException(m?.Name)
    };
}
