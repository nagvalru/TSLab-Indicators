using System.Numerics;
using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var start = new DateTime(2026, 12, 10);
var block = new TTMTrend();
Require(block.TTMperiod == 10, "Default");
Require(typeof(TTMTrend).GetProperty("ClassicCandles") is null, "No unused flag");
DataBar Bar(double low, double high, double close, int i = 0)
    => new(start.AddMinutes(i), low, high, low, close, i + 2, 231);

IDataBar[] Run(IDataBar[] bars, int period = 10)
{
    var sec = Feed.New(bars);
    block.TTMperiod = period;
    var output = block.Execute(sec);
    Require(output != sec && output.Bars.Count == bars.Length, "Output shape");
    return output.Bars.ToArray();
}

// Independent exact integer reference for prices quoted in hundredths.
// Keep separate sums for highs and lows and compare by cross multiplication.
void Verify(IDataBar[] bars, int n)
{
    var actual = Run(bars, n);
    BigInteger hi = 0, lo = 0, denominator = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = bars[i];
        var y = actual[i];
        long l = (long)Math.Round(b.Low * 100), h = (long)Math.Round(b.High * 100);
        long c = (long)Math.Round(b.Close * 100);
        if (i < n)
        {
            hi += h;
            lo += l;
            ++denominator;
        }
        else
        {
            hi = hi * (n - 1) + denominator * (2 * h);
            lo = lo * (n - 1) + denominator * (2 * l);
            denominator *= n + 1;
        }
        bool down = 3 * c * denominator < hi + 2 * lo;
        Require(y.Open == (down ? b.High : b.Low) && y.Close == (down ? b.Low : b.High), $"N={n}, i={i}");
        Require(y.Low == b.Low && y.High == b.High && y.Low <= y.High, "Preserve range");
        Require(y.Date == b.Date && y.Interest == b.Interest && y.Volume == b.Volume, "Bar data");
        Require(!ReferenceEquals(y, b), "Independent bar");
    }
}

Run([]);
var quotes = new BidAskBar(start, 99, 120, 90, 99, 154, 28, new TradeNumber(131))
{
    Bid = 98, Ask = 100, AskQty = 18, BidQty = 19, OriginalFirstIndex = 38,
    OriginalLastIndex = 41, IsAdditional = true, PotensialOpen = 101, IsReadonly = true
};
var q = (BidAskBar)Run([quotes])[0];
Require(q.Open == 120 && q.High == 120 && q.Low == 90 && q.Close == 90, "Down bar with ordered high and low");
Require(q.Interest == 28 && q.Volume == 154 && q.Bid == 98 && q.Ask == 100
    && q.AskQty == 18 && q.BidQty == 19 && q.FirstTradeId.Equals(quotes.FirstTradeId), "Quote metadata");
Require(q.IsAdditional && q.IsReadonly && q.OriginalFirstIndex == 38 && q.OriginalLastIndex == 41
    && q.PotensialOpen == 101, "Flags and source mapping");
Require(quotes.Open == 99 && quotes.Close == 99 && quotes.IsReadonly && quotes.IsAdditional, "Input unchanged");

// A synthetic security can supply bars but refuse to clone itself.
var original = Feed.New([quotes]);
((Feed)(object)original).SupportsClone = false;
var synthetic = block.Execute(original);
var nested = block.Execute(synthetic);
foreach (var output in new[] {synthetic,nested})
{
    var dataBar = output.Bars.Single();
    Require(dataBar.Date == start && dataBar.High == 120 && dataBar.Low == 90
        && dataBar.Open == 120 && dataBar.Close == 90 && dataBar.Volume == 154
        && dataBar.Interest == 28, "Synthetic security");
}

var rng = new Random(200);
IDataBar[] data = Enumerable.Range(0, 360).Select(i =>
{
    int l = rng.Next(-9000, 3000) + (i == 141 ? 20000 : 0);
    int h = l + rng.Next(0, 6000);
    return (IDataBar)Bar(l / 100d, h / 100d, rng.Next(l, h + 1) / 100d, i);
}).ToArray();
var step = Enumerable.Range(0, 230).Select(i => (IDataBar)Bar(i < 110 ? 0 : -20, 10, i < 110 ? 5 : -8, i)).ToArray();
foreach (int n in Enumerable.Range(6, 95))
{
    Verify(data, n);
    Verify(step, n);
    Verify([Bar(90,120,99), Bar(90,120,100), Bar(90,120,110), Bar(90,120,111)], n);
    foreach (var (l,h,c) in new[] { (.1,.7,.3), (-.5,.1,-.3), (0d,3e305,1e305), (0d,3e-305,1e-305) })
    {
        double[] prices = [Math.BitDecrement(c), c, Math.BitIncrement(c)];
        var test = Enumerable.Range(0, 130).Select(i => (IDataBar)Bar(l,h,prices[i % 3],i)).ToArray();
        var result = Run(test,n);
        for (int i = 0; i < result.Length; i++)
            Require(result[i].Open == (i % 3 == 0 ? h : l), "Strict comparison at one third");
    }
    // Variable ranges with the same one-third point exercise the recurrence.
    var same = Enumerable.Range(0, 119).Select(i => (IDataBar)Bar(i%2==0?.1:.2, i%2==0?.7:.5,
        i%9==8 ? Math.BitDecrement(.3) : .3, i)).ToArray();
    var z = Run(same,n);
    for (int i=0; i<z.Length; ++i) Require((z[i].Open > z[i].Close) == (i%9==8), "Tie after EMA update");
}
Verify(Enumerable.Range(0, 150).Select(i => (IDataBar)Bar(50.3,50.3,50.3,i)).ToArray(),10);
// Different ranges can have the same one-third point. Check exact ties
// interleaved with ordinary closes, including a small earlier bias.
foreach (int bias in new[] { -1, 0, 1 })
{
    var repeated = Enumerable.Range(0, 10000).Select(i => (IDataBar)
        Bar(i % 2 == 0 ? .1 : .2, i == 0 ? (70 + bias) / 100.0 : i % 2 == 0 ? .7 : .5,
            (29 + i % 3) / 100.0, i)).ToArray();
    var y = Run(repeated, 100);
    for (int i = 0; i < y.Length; ++i)
        Require((y[i].Open > y[i].Close) == (i % 3 == 0 || (i % 3 == 1 && bias > 0)), "Repeated boundary");
}
var mixed = Run([Bar(-1e308,1e308,0), Bar(-1e308,1e308,-9e307)]);
Require(mixed[0].Open < mixed[0].Close && mixed[1].Open > mixed[1].Close, "Opposite large prices");
foreach (var gap in new[] {Bar(double.NaN,90,88),Bar(1,double.PositiveInfinity,2),Bar(1,2,double.NaN),Bar(9,8,7)})
{
    var outp = Run([.. data[..40],gap,.. data]);
    Require(double.IsNaN(outp[40].Open) && double.IsNaN(outp[40].Close), "Missing values");
    Require(outp[41..].Select(x=>(x.Open,x.Close)).SequenceEqual(Run(data).Select(x=>(x.Open,x.Close))), "Restart");
}
foreach (int n in new[] {6,10,50,100})
{
    var full = Run(data,n);
    foreach (int i in new[]{1,2,n-1,n,n+1,n+10,122,243})
    {
        var shortRun = Run(data[..i],n);
        for (int j=0; j<i; ++j)
            Require(full[j].Open==shortRun[j].Open && full[j].Close==shortRun[j].Close, "Prefix");
    }
}
if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var day = doc.RootElement.GetProperty("Src").EnumerateArray().Select((b,i) => (IDataBar)
        new DataBar(start.AddMinutes(i), b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), b.GetProperty("volume").GetDouble(), 0)).ToArray();
    Require(day.Length == 1440, "Day length");
    for (int n=6; n<=100; ++n) Verify(day,n);
}
Console.WriteLine($"TTMTrend: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    public bool SupportsClone { get; set; } = true;
    public static ISecurity New(IDataBar[] data)
    {
        var instance = Create<ISecurity,Feed>();
        ((Feed)(object)instance).bars = data;
        return instance;
    }
    protected override object? Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => bars,
        "get_Symbol" => "Source",
        "get_IntervalInstance" => default(Interval),
        "CloneAndReplaceBars" when !SupportsClone => throw new NotSupportedException(),
        "CloneAndReplaceBars" => New(((IEnumerable<IDataBar>)args![0]!).ToArray()),
        _ => throw new NotSupportedException(m?.Name)
    };
}
