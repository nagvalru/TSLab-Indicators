using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { ++checks; return; }
    throw new Exception($"Expected {typeof(T).Name}");
}
static T Stub<T>(Func<MethodInfo, object?> read) where T : class
{
    var stub = DispatchProxy.Create<T, MarketData>();
    ((MarketData)(object)stub).Read = (m, _) => read(m);
    return stub;
}
static ITrade Fill(double price, double quantity, TradeDirection side) => Stub<ITrade>(m => m.Name switch
{
    "get_Price" => price,
    "get_Direction" => side,
    "get_Quantity" => quantity,
    _ => throw new NotSupportedException(m.Name)
});
static ISecurity Source(int interval, DateTime[] dates, ITrade[][]? trades = null,
    (int first, int last)[]? map = null, string symbol = "RIH7", double tick = .1, double lot = 10)
{
    var bars = dates.Select((date, i) => Stub<IDataBar>(m => m.Name switch
    {
        "get_Date" => date, "get_OriginalFirstIndex" => map![i].first,
        "get_OriginalLastIndex" => map![i].last, _ => throw new NotSupportedException(m.Name)
    })).ToArray();
    var description = Stub<IDataSourceSecurity>(m => m.Name == "get_Name" ? symbol : throw new NotSupportedException(m.Name));
    var instrument = DispatchProxy.Create<ISecurity, MarketData>();
    ((MarketData)(object)instrument).Read = (m, args) => m.Name switch
    {
        "get_Bars" => bars, "get_SecurityDescription" => description,
        "get_Tick" => tick, "get_LotSize" => Convert.ChangeType(lot, m.ReturnType),
        "get_IntervalBase" => DataIntervals.MINUTE,
        "get_IntervalInstance" => new Interval(interval, DataIntervals.MINUTE),
        "GetTrades" => trades![(int)args[0]!],
        _ => throw new NotSupportedException(m.Name)
    };
    return instrument;
}
static IContext Local()
{
    var store = new Dictionary<string, object>();
    var ctx = DispatchProxy.Create<IContext, MarketData>();
    ((MarketData)(object)ctx).Read = (m, args) =>
    {
        if (m.Name == "LoadObject" && args.Length == 2 && args[1] is false)
            return store.GetValueOrDefault((string)args[0]!);
        if (m.Name == "StoreObject" && args[2] is false)
        {
            store[(string)args[0]!] = args[1]!;
            return null;
        }
        throw new NotSupportedException(m.Name);
    };
    return ctx;
}
var ctx = Local();
var feeder = new BaseClasterizatorHnd { Context = ctx };
var groups = new ClasteredBarsHnd { Context = ctx };
var merge = new CompressClasteredBarsHnd { Context = ctx };
var origin = new DateTime(2026, 12, 22, 10, 0, 0);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var empty = Source(1, [], []);
var peak = new VoPHnd { Context = ctx };
Check(peak.UpBorder && peak.CorePct == 80, "Default mode");
Throws<ArgumentNullException>(() => peak.Execute(null!, []));
Throws<ArgumentNullException>(() => peak.Execute(empty, null!));
Throws<ArgumentNullException>(() => new VoPHnd().Execute(empty, []));
Throws<InvalidOperationException>(() => peak.Execute(empty, []));
groups.Execute(feeder.Execute(empty), []);
Check(peak.Execute(empty, []).Count == 0, "Empty input");
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, 2147483647.5 })
    Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [bad]));
foreach (int bad in new[] { -1, 0, 29, 101 })
{
    peak.CorePct = bad;
    Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, []));
}
peak.CorePct = 80;
var tape = new ITrade[][] {
    [Fill(81880,4,sell), Fill(81900,1,sell), Fill(81920,7,buy), Fill(81940,7,unknown), Fill(81960,9,buy)],
    [Fill(81900,4,buy), Fill(81920,37,sell), Fill(81940,13,sell), Fill(81960,14,sell)],
    [Fill(20,1,buy), Fill(40,8,sell), Fill(60,1,buy)],
    [],
    [Fill(-40,3,buy), Fill(0,4,sell), Fill(20,3,buy)],
    [Fill(20,3,buy), Fill(60,3,sell), Fill(100,3,unknown)],
    [Fill(0,5,unknown), Fill(-20,5,sell)],
    [Fill(-10,1,unknown)]
};
var dates = Enumerable.Range(0,tape.Length).Select(i=>origin.AddMinutes(i)).ToArray();
var sample = Source(1, dates, tape, tick: 10, lot: 1);
groups.Execute(feeder.Execute(sample),[2]);
double nan = double.NaN;
void CheckArea(int share, double[] low, double[] high)
{
    peak.CorePct = share;
    peak.UpBorder = true;
    Check(peak.Execute(sample,[2.5]).SequenceEqual(high), $"Upper edge at {share}%");
    peak.UpBorder = false;
    Check(peak.Execute(sample,[2,42]).SequenceEqual(low), $"Lower edge at {share}%");
}
CheckArea(80, [81920,81920,40,nan,-40,20,-20,-20], [81970,81970,50,nan,30,110,10,-10]);
CheckArea(30, [81960,81920,40,nan,0,60,-20,-20], [81970,81930,50,nan,10,70,-10,-10]);
CheckArea(100,[81880,81900,20,nan,-40,20,-20,-20],[81970,81970,70,nan,30,110,10,-10]);
Throws<InvalidOperationException>(() => peak.Execute(sample,[3]));
var merged = Source(2, [dates[0],dates[2],dates[4],dates[6]],null,[(0,1),(2,3),(4,5),(6,7)],tick:10,lot:1);
merge.Execute(sample,merged,[2]);
Check(peak.Execute(merged,[2]).SequenceEqual(new double[]{81880,20,-40,-20}), "Compressed lower");
peak.UpBorder = true;
Check(peak.Execute(merged,[2]).SequenceEqual(new double[]{81970,70,110,10}), "Compressed upper");
feeder.Execute(sample);
Throws<InvalidOperationException>(() => peak.Execute(merged,[2]));
Throws<InvalidOperationException>(() => peak.Execute(sample,[2]));

// Reference uses sorted integer price ticks and a queue on either side of the mode.
static (double lo, double hi) Expected((int tick, int qty)[] trades, int width, int pct)
{
    if (trades.Length == 0) return (double.NaN, double.NaN);
    var levels = trades.GroupBy(x => (long)Math.Floor((double)x.tick/width)*width)
        .Select(g => (price:g.Key, volume:g.Sum(x => x.qty))).OrderBy(x => x.price).ToList();
    long center = levels.First().price + levels.Last().price;
    var start = levels.OrderByDescending(x => x.volume).ThenBy(x => Math.Abs(2*x.price-center)).First();
    long lo = start.price, hi = lo;
    int need = (trades.Sum(x => x.qty) * pct + 99) / 100 - start.volume;
    var lower = new Queue<(long price,int volume)>(levels.Where(x=>x.price<lo).Reverse());
    var higher = new Queue<(long price,int volume)>(levels.Where(x=>x.price>hi));
    while (need > 0)
    {
        lower.TryPeek(out var l);
        higher.TryPeek(out var h);
        if (l.volume == h.volume)
        {
            lo=lower.Dequeue().price;
            hi=higher.Dequeue().price;
            need-=l.volume+h.volume;
        }
        else if (l.volume > h.volume) { lo=lower.Dequeue().price; need-=l.volume; }
        else { hi=higher.Dequeue().price; need-=h.volume; }
    }
    return ((double)(lo/10m),(double)((hi+width-1)/10m));
}
var rng = new Random(485);
var sides = new[]{ buy, sell, unknown };
var times = Enumerable.Range(0,500).Select(i=>origin.AddMinutes(i).AddDays(i/90)).ToArray();
var raw = times.Select((_,i)=>Enumerable.Range(0,i%9==0?0:rng.Next(1,17))
    .Select(j=>(tick:rng.Next(-18,20),qty:rng.Next(1,14))).ToArray()).ToArray();
var source = Source(1,times,raw.Select(a=>a.Select(x=>Fill(x.tick/10d,x.qty,sides[rng.Next(3)])).ToArray()).ToArray());
feeder.Execute(source);
foreach (var (w,step) in new (double,int)[] {(-2,1),(0,1),(1,1),(1.5,2),(2.5,2),
    (Math.BitDecrement(2.5),2),(Math.BitIncrement(2.5),3),(3.5,4),(10,10),(2147483647.4,int.MaxValue)})
{
    groups.Execute(source, [w]);
    foreach (var pct in new[]{30,31,40,50,60,70,79,80,81,90,99,100})
    {
        peak.CorePct=pct;
        peak.UpBorder=true;
        var upper=peak.Execute(source,[w,98]);
        peak.UpBorder=false;
        var lower=peak.Execute(source,[w]);
        if (step==1) Check(lower.SequenceEqual(peak.Execute(source,[])), "Empty width");
        for (int i=0;i<times.Length;i++)
        {
            var expected=Expected(raw[i],step,pct);
            Check(expected.lo.Equals(lower[i]), $"Lower at {i} for {w}/{pct}: {expected.lo} vs {lower[i]}");
            Check(expected.hi.Equals(upper[i]), $"Upper at {i} for {w}/{pct}: {expected.hi} vs {upper[i]}");
        }
    }
}
Console.WriteLine($"VoPHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
