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

var block = new ThreeLineBreak();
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
    int n = block.LinesBreak;
    // Independent reference: compare the close with every earlier high or low.
    // The most recent non-zero event determines direction, with +1 as the seed.
    int direction = 1;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        var v = raw[i];
        var src = bars[i];
        if (i >= n)
        {
            var window = raw[(i - n)..i];
            if (window.All(q => q.Low > v.Close)) direction = -1;
            if (window.All(q => q.High < v.Close)) direction = 1;
        }
        Require(b.Open == (direction > 0 ? v.Low : v.High) &&
                b.Close == (direction > 0 ? v.High : v.Low), "Direction");
        Require(b.High == v.High && b.Low == v.Low, "Range");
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


Require(block.LinesBreak == 3, "Default period");
bool Same(IDataBar a, IDataBar b) =>
    (a.Open, a.High, a.Low, a.Close) == (b.Open, b.High, b.Low, b.Close);
var rng = new Random(334);
var sample = Enumerable.Range(0, 25000).Select(i =>
{
    double o = rng.Next(-10000, 10000) / 8d, c = o + rng.Next(-900, 900) / 8d;
    return Bar(i, o, Math.Max(o, c) + rng.Next(50), Math.Min(o, c) - rng.Next(50), c);
}).ToArray();
for (int n = 3; n <= 6; n++)
{
    block.LinesBreak = n;
    var all = Verify(sample);
    Verify(sample[9..76], true);
    for (int k = 0; k <= 35; k++)
        Require(Verify(sample[..k]).Zip(all, Same).All(v => v), "Stable prefix");
    foreach (double anchor in new[] { -12d, 0d, 12d })
    {
        double lo = anchor - 1, hi = anchor + 1;
        IDataBar[] seed = Enumerable.Range(0, n).Select(i => Bar(i, hi, hi, lo, lo)).ToArray();
        foreach (double x in new[] { Math.BitDecrement(lo), lo, Math.BitIncrement(lo) })
        {
            var tail = Bar(n, anchor, hi + 30, lo - 30, x);
            var b = Verify([..seed, tail])[^1];
            Require((b.Close < b.Open) == (x < lo), "Strict lower threshold, ignore wicks");
        }
        IDataBar down = Bar(n, anchor, hi, lo - 1, lo - 1);
        foreach (double x in new[] { Math.BitDecrement(hi), hi, Math.BitIncrement(hi) })
        {
            var tail = Bar(n + 1, anchor, hi + 30, lo - 30, x);
            var b = Verify([..seed, down, tail])[^1];
            Require((b.Close > b.Open) == (x > hi), "Strict upper threshold, ignore wicks");
        }
        var flat = Bar(n + 1, anchor, anchor, anchor, anchor);
        var inside = Bar(n + 2, anchor, hi, lo, anchor);
        var quote = new BidAskBar(start.AddMinutes(n + 3), anchor, hi, lo, anchor, 250, 125)
        {
            Bid = lo, Ask = hi, BidQty = 5, AskQty = 9, BuyCount = 17, SellCount = 31,
            StepPrice = 1, Volatility = .25, TheoreticalPrice = 26
        };
        var body = Verify([..seed, down, flat, inside, quote]);
        Require(body[n + 1].Open == body[n + 1].Close &&
                body[n + 2].Open == hi && body[^1].Close == lo, "Zero range keeps state");
        var revised = Verify([..seed, Bar(n, anchor, hi, lo - 1, lo), flat, inside, quote]);
        Require(revised.Take(n).Zip(body, Same).All(v => v) && revised[^1].Close == hi, "Historical correction");
        var shifted = Verify([flat, inside, quote]);
        Require(shifted[^1].Close == hi, "Reset on a new start");
        seed[0] = Bar(0, anchor, hi, lo - 2, lo);
        var breakAfterExpiry = Verify([..seed, Bar(n, anchor, hi, lo, anchor), Bar(n + 1, anchor, hi, lo - 1, lo - 1)]);
        Require(breakAfterExpiry[n].Close == hi && breakAfterExpiry[n + 1].Close == lo - 1, "Expired minimum");
    }
}
foreach (int n in new[] { int.MinValue, 0, 2, 7, int.MaxValue })
{
    block.LinesBreak = n;
    try
    {
        block.Execute(Feed.New(sample));
        throw new InvalidOperationException("Bad period accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"ThreeLineBreak: {checks} checks passed.");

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
