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

var block = new AtrRenkoCandles();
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
    var edges = new (decimal Low, decimal High)[bars.Length];
    decimal low = 0, high = 0, step = 0, atr = 0;
    decimal multiplier = (decimal)block.atrK;
    bool up = true;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        var v = raw[i];
        var src = bars[i];
        decimal c = (decimal)v.Close;
        int n = Math.Min(block.atrPeriod, i + 1);
        decimal prev = i == 0 ? c : (decimal)raw[i - 1].Close;
        decimal tr = Math.Max((decimal)v.High, prev) - Math.Min((decimal)v.Low, prev);
        atr = (atr * (n - 1) + tr) / n;
        if (i < 2)
        {
            low = (decimal)v.Low;
            high = (decimal)v.High;
            step = multiplier * (high - low);
        }
        else if (c > high || c < low)
        {
            bool rising = c > high;
            decimal dist = rising ? c - high : low - c;
            if (dist >= step)
            {
                decimal width = step;
                bool reset = i >= 11 && new[] { i - 5, i - 10 }.All(j =>
                    Math.Abs(rising ? edges[j].High - high : edges[j].Low - low) <= step * 1e-22m);
                if (reset || step == 0)
                {
                    decimal measure = atr;
                    if (measure > 0) width = multiplier * measure;
                }
                if (width > 0 && dist >= width)
                {
                    step = width;
                    up = rising;
                    while (c - high >= width) { low = high; high += width; }
                    while (low - c >= width) { high = low; low -= width; }
                }
            }
        }
        edges[i] = (low, high);
        Require(Math.Abs(b.Low - (double)low) < 1e-8 && Math.Abs(b.High - (double)high) < 1e-8, $"Bounds at {i}, K={block.atrK} period={block.atrPeriod} input={c} got {b.Low}, {b.High} expected {low}, {high} width={step} prev={edges[Math.Max(i-1,0)]}");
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


Require(block.atrK == 1 && block.atrPeriod == 500, "Defaults");
bool Same(IDataBar a, IDataBar b) =>
    (a.Open, a.High, a.Low, a.Close) == (b.Open, b.High, b.Low, b.Close);
var rng = new Random(339);
var sample = Enumerable.Range(0, 1450).Select(i =>
{
    double o = rng.Next(-2500, 2500) / 8d, c = o + rng.Next(-900, 900) / 8d;
    return Bar(i, o, Math.Max(o, c) + rng.Next(50), Math.Min(o, c) - rng.Next(50), c);
}).ToArray();
sample[4] = new BidAskBar(start.AddMinutes(4), 12, 15, 11, 14, 110, 341, 7)
{
    Bid = 13, Ask = 14, BidQty = 112, AskQty = 92, BuyCount = 25, SellCount = 31,
    StepPrice = 10, Volatility = 0.12, TheoreticalPrice = 13.5
};
foreach (int period in Enumerable.Range(2, 19).Select(x => x * 50))
foreach (double k in new[] { 0.1, 0.35, 0.8, 1 })
{
    block.atrK = k;
    block.atrPeriod = period;
    var all = Verify(sample);
    if (period <= 500)
    {
        var related = new AdaptiveRenkoCandles { K = k, VltPeriod = period, VltMethod = 0 };
        Require(related.Execute(Feed.New(sample)).Bars.Zip(all, Same).All(v => v), "ATR mode equivalence");
    }
    Verify(sample[9..76], true);
    for (int n = 0; n <= 14; n++)
        Require(Verify(sample[..n]).Zip(all, Same).All(v => v), "Stable prefix");
    Require(Verify(sample[..1001]).Zip(all, Same).All(v => v), "Full period prefix");
}
block.atrK = 1;
block.atrPeriod = 100;
var late = Enumerable.Range(0, 120).Select(i => Bar(i, 100, 101, 99, 100)).Append(Bar(120, 110, 111, 109, 110)).ToArray();
foreach (int n in new[] { 100, 500, 1000 })
{
    block.atrPeriod = n;
    foreach (double x in new[] { 110d, 85d })
    {
        var series = Enumerable.Range(0, 1020).Select(i => Bar(i, 100, 101, 99, 100))
            .Append(Bar(1020, x, x + 1, x - 1, x)).ToArray();
        var last = Verify(series)[1020];
        // TR is 2 throughout the flat section, then 11 (up) or 16 (down).
        double size = 2 + (x > 100 ? 9 : 14) / (double)n;
        Require(Math.Abs(last.High - last.Low - size) < 1e-12, "Wilder update after full window");
        Require(x > 100 ? last.Close <= x && last.Close > x-size : last.Close >= x && last.Close < x+size,
                "Last complete step");
    }
}
block.atrPeriod = 100;
var wide = late.Select((x,i) => i < 2 ? x : Bar(i, x.Open, x.Close + 10, x.Close - 10, x.Close)).ToArray();
Require(Verify(wide)[120].High == 101, "Wait for the new size");
var calm = late.Take(11).Append(Bar(11, 104, 104, 104, 104)).ToArray();
Require(Verify(calm)[11].High == 103.16666666666667, "First TR includes the first bar");
{
    var flat = Enumerable.Range(0, 105).Select(i => Bar(i, 100, 100, 100, 100)).Append(Bar(105, 101, 101, 101, 101)).ToArray();
    var moved = block.Execute(Feed.New(flat)).Bars[105];
    Require(moved.High > 100 && moved.High <= 101, "Recovery from zero range");
    foreach (double x in new[] { Math.BitDecrement(103d), 103d, Math.BitIncrement(103d), Math.BitDecrement(97d), 97d, Math.BitIncrement(97d), 117d, 83d })
    {
        var b = block.Execute(Feed.New([late[0], late[1], Bar(2, x, x, x, x)])).Bars[2];
        double expected = x >= 103 ? (x == 117 ? 117 : 103) : x <= 97 ? (x == 83 ? 83 : 97) : 101;
        Require(b.Close == expected, "Exact threshold and adjacent doubles");
    }
    block.atrK = 1;
    var source = Feed.New(sample);
    double stepped = 1;
    for (int i = 0; i <= 18; i++)
    {
        int tenths = Math.Abs(9 - i) + 1;
        block.atrK = stepped;
        var panel = block.Execute(source).Bars;
        block.atrK = tenths / 10d;
        Require(block.Execute(source).Bars.Zip(panel, Same).All(x => x), "Panel traversal");
        stepped += i < 9 ? -0.1 : 0.1;
    }
}
foreach (var (k, n) in new (double,int)[] { (0.099,100), (1.001,100), (double.NaN,100), (1,99), (1,1001) })
{
    try
    {
        block.atrK = k;
        block.atrPeriod = n;
        block.Execute(Feed.New(sample));
        throw new InvalidOperationException("Bad settings accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"AtrRenkoCandles: {checks} checks passed.");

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
