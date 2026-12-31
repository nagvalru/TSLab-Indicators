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

var block = new HeikenAshi();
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
    decimal nextOpen = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        Require(opens[i] == b.Open && highs[i] == b.High &&
                lows[i] == b.Low && closes[i] == b.Close, "Native price blocks");
        var src = bars[i];
        var v = raw[i];
        // Independent decimal reference for prices in eighths of a point.
        decimal close = ((decimal)v.Open + (decimal)v.High + (decimal)v.Low + (decimal)v.Close) / 4;
        decimal open = i == 0 ? ((decimal)v.Open + (decimal)v.Close) / 2 : nextOpen;
        nextOpen = (open + close) / 2;
        bool Near(double x, decimal expected) => Math.Abs(x - (double)expected) <= 5e-11;
        Require(Near(b.Open, open) && Near(b.Close, close), "Body");
        Require(Near(b.High, Math.Max((decimal)v.High, open)) &&
                Near(b.Low, Math.Min((decimal)v.Low, open)), "Extremes");
        Require(b.Volume == v.Volume && b.Interest == v.Interest && b.Date == src.Date, "Market data");
        Require(b.OriginalFirstIndex == src.OriginalFirstIndex && b.OriginalLastIndex == src.OriginalLastIndex
                && b.IsReadonly == src.IsReadonly && b.IsAdditional == src.IsAdditional
                && b.FirstTradeId == src.FirstTradeId, "Metadata");
        Require(b != src && (src.Open, src.High, src.Low, src.Close, src.Volume, src.Interest) == v,
                "Input unchanged");
    }
    return output.Bars.ToArray();
}

IDataBar[] sample = [Bar(0, 100, 110, 98, 104), Bar(1, 110, 120, 108, 114),
    Bar(2, 120, 130, 118, 124), Bar(3, 130, 140, 128, 134), Bar(4, 0, 0, 0, 0),
    Bar(5, -12, -9, -17, -10), Bar(6, -2, 2, -2, 2)];
var all = Verify(sample);
Require(all[0].Open == 102 && all[0].Close == 103, "Seed");
Require(all[1].Open == 102.5 && all[1].Low == 102.5 && all[1].Close == 113, "Second candle");
Require(all[2].Open == 107.75 && all[2].Low == 107.75 && all[2].Close == 123, "Upward gap");
Require(all[4].High == all[4].Open && all[4].High > 0, "Downward gap");
for (int n = 0; n <= sample.Length; ++n)
{
    var prefix = Verify(sample[..n]);
    for (int i = 0; i < n; ++i)
    {
        var a = all[i];
        var b = prefix[i];
        Require((a.Open, a.High, a.Low, a.Close) == (b.Open, b.High, b.Low, b.Close), "Stable prefix");
    }
}
Verify(sample, true);
var shift = Verify(sample[1..]);
Require(shift[1].Open == 112.5 && shift[1].Close == all[2].Close, "New seed");
var edited = Verify([.. sample[..^1], Bar(6, -2, 4, -2, 4)]);
Require(edited[^1].Open == all[^1].Open && edited[^1].Close != all[^1].Close, "Partial bar");
var revised = Verify([Bar(0, 100, 114, 98, 104), .. sample[1..]]);
Require(revised[1].Open - all[1].Open == .5 && revised[2].Open - all[2].Open == .25, "Correction");
var rng = new Random(331);
IDataBar[] large = Enumerable.Range(0, 30000).Select(i =>
{
    double o = rng.Next(-700000, 700000) / 8d, c = o + rng.Next(-5000, 5000) / 8d;
    return Bar(i, o, Math.Max(o, c) + rng.Next(50), Math.Min(o, c) - rng.Next(50), c);
}).ToArray();
Verify(large);
Verify(large[..125]);
Verify(Enumerable.Range(0, 512).Select(i => Bar(i, 7, 7, 7, 7)).ToArray());
foreach (var value in new[] { double.MaxValue, double.MinValue, double.Epsilon, 0.0 })
{
    var extreme = block.Execute(Feed.New([Bar(0, value, value, value, value)])).Bars[0];
    Require(extreme.Open == value && extreme.Close == value && extreme.Low == value && extreme.High == value,
        "Flat prices must remain flat");
}
Console.WriteLine($"HeikenAshi: {checks} checks passed.");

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
