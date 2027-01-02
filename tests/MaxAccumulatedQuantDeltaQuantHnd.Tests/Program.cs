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
var peak = new MaxAccumulatedQuantDeltaQuantHnd { Context = ctx };
Check(peak.Direction == TradeDirection.Unknown && peak.NewDayReset && peak.UseDayNotBars, "Defaults");
Throws<ArgumentNullException>(() => peak.Execute(null!, [], []));
Throws<ArgumentNullException>(() => peak.Execute(empty, null!, []));
Throws<ArgumentNullException>(() => peak.Execute(empty, [], null!));
Throws<InvalidOperationException>(() => peak.Execute(empty, [], []));
groups.Execute(feeder.Execute(empty), []);
Check(peak.Execute(empty, [], []).Count == 0, "Empty input");
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, 2147483647.5 })
{
    Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [bad], []));
    Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [], [bad]));
}
peak.Direction = (TradeDirection)71;
Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [], []));
peak.Direction = sell;
peak.UseDayNotBars = false;
var tape = new ITrade[][] {
    [Fill(81920, 6, sell), Fill(81880, 6, sell), Fill(81840, 100, buy)], [],
    [Fill(81920, 2, sell)], [Fill(81880, 2, sell)], [Fill(81820, 3, unknown)], []
};
var dates = Enumerable.Range(0, tape.Length).Select(i => origin.AddMinutes(i)).ToArray();
var sample = Source(1, dates, tape, tick: 10, lot: 1);
groups.Execute(feeder.Execute(sample), [2.5]);
Check(peak.Execute(sample, [2, 1], [4, 1]).SequenceEqual(new double[] {-6,-6,-8,-8,0,0}), "Tie, empty bar and reset");
Array.Reverse(tape[0]);
groups.Execute(feeder.Execute(sample), [2]);
Check(peak.Execute(sample, [2.5], [4])[0] == -6, "Same result after reversing equal volumes");
peak.Direction = unknown;
Check(peak.Execute(sample,[1.5],[5]).SequenceEqual(new double[] {100,100,100,100,100,0}), "Largest magnitude and unknown trade exclusion");
Throws<InvalidOperationException>(() => peak.Execute(sample,[3],[]));
var merged = Source(3, [dates[0],dates[3]],null,[(0,2),(3,5)],tick:10,lot:1);
merge.Execute(sample,merged,[2]);
peak.Direction = sell;
Check(peak.Execute(merged,[2],[2]).SequenceEqual(new double[]{-8,-8}), "Compressed input");
feeder.Execute(sample);
Throws<InvalidOperationException>(() => peak.Execute(merged,[2],[]));
Throws<InvalidOperationException>(() => peak.Execute(sample,[2],[]));
groups.Execute(sample, [2]);
var copy = peak.Execute(sample,[2],[4]);
tape[0][0] = Fill(81920, 99, sell);
groups.Execute(feeder.Execute(sample), [2]);
var changed = peak.Execute(sample,[2],[4]);
Check(changed[0] == -105 && copy[0] == -6 && copy.Skip(4).SequenceEqual(changed.Skip(4)), "History revision");
// Do not sum two equally large clusters. Fractional lots must survive a reset.
var small = Source(1, dates[..3], [
    [Fill(1, 5, buy), Fill(-1, 5, buy), Fill(-1, 80, sell)],
    [Fill(-1, 2.5, buy)], [Fill(0, 1.25, buy)]
], tick: 1, lot: 10);
peak.Direction = buy;
groups.Execute(feeder.Execute(small), [1]);
Check(peak.Execute(small,[1],[2]).SequenceEqual(new[] { .5, .5, .125 }), "Partial lots");
// Opposite signs of equal size, a retreating leader, reversal, and a full cancellation.
var shifts = Source(1, dates, [
    [Fill(1, 10, sell), Fill(-1, 10, buy), Fill(0, 3, buy), Fill(0, 200, unknown)],
    [Fill(-1, 9, sell)], [Fill(1, 10, buy)], [Fill(0, 9, sell)],
    [Fill(-1, 1, sell), Fill(0, 6, buy)], [Fill(3, 5, unknown)]
], tick: 1, lot: 1);
groups.Execute(feeder.Execute(shifts), [1]);
foreach (var (direction, expected) in new (TradeDirection, double[])[] {
    (buy, [10,3,3,1,0,0]), (sell, [-10,-10,0,-6,0,0]), (unknown, [10,-10,3,-6,0,0])
})
{
    peak.Direction = direction;
    Check(peak.Execute(shifts, [1], [6]).SequenceEqual(expected), "Changing and tied extremes");
}
var equal = Source(1, dates[..3], [
    [Fill(1, 11, buy),Fill(2, 11, buy)], [Fill(1, 11, sell)], [Fill(2, 9, sell)]
], tick: 1, lot: 1);
groups.Execute(feeder.Execute(equal), [1]);
Check(peak.Execute(equal, [1], [3]).SequenceEqual(new double[] {11,11,2}), "Keep the other tied level");
var rng = new Random(479);
var date = origin;
var times = Enumerable.Range(0,96).Select(i => date = i is 1 or 14 or 38 or 55 or 73 or 84
    ? date.AddDays(i == 14 ? 3 : 1) : date.AddMinutes(1)).ToArray();
var sides = new[] {buy,sell,unknown};
var raw = times.Select((_,i) => Enumerable.Range(0,i % 7 == 0 ? 0 : rng.Next(1,9))
    .Select(j => (tick:rng.Next(-12,15),qty:rng.Next(1,11),side:sides[rng.Next(3)])).ToArray()).ToArray();
var trades = raw.Select(a => a.Select(x=>Fill(x.tick/10d,x.qty,x.side)).ToArray()).ToArray();
var source = Source(1,times,trades);
feeder.Execute(source);
foreach (var (w,step) in new (double,int)[] {(-2,1),(1,1),(1.5,2),(2.5,2),(3.5,4),(10,10)})
{
    groups.Execute(source, [w]);
    foreach (var (p,size) in new (double,int)[] {(-1,1),(0,1),(1,1),(1.5,2),(2.5,2),
        (Math.BitDecrement(2.5),2),(Math.BitIncrement(2.5),3),(3.5,4),(7,7),(2147483647.4,int.MaxValue)})
    foreach (bool days in new[] {false,true})
    foreach (bool reset in new[] {false,true})
    foreach (var side in sides)
    {
        peak.Direction = side;
        peak.UseDayNotBars = days;
        peak.NewDayReset = reset;
        var got = peak.Execute(source, [w, 15], [p, 902]);
        Check(got.Count == times.Length,"Length");
        if (step == 1 && size == 1) Check(got.SequenceEqual(peak.Execute(source, [], [])),"Empty inputs");
        // Construct explicit segments first. Recount each prefix directly from trades.
        IEnumerable<IEnumerable<int>> segments;
        var ids = Enumerable.Range(0,times.Length);
        if (days) segments = ids.GroupBy(i=>times[i].Date).Chunk(Math.Min(size,96)).Select(a=>a.SelectMany(g=>g));
        else if (reset) segments = ids.GroupBy(i=>times[i].Date).SelectMany(g=>g.Chunk(Math.Min(size,96)));
        else segments = ids.Chunk(Math.Min(size,96));
        foreach (var group in segments)
        {
            var indices = group.ToArray();
            foreach (int i in indices)
            {
                var values = indices.TakeWhile(j=>j<=i).SelectMany(j=>raw[j])
                    .GroupBy(x=>decimal.Floor((decimal)x.tick/step)*step/10)
                    .Select(g=>(g.Where(x=>x.side==buy).Sum(x=>x.qty) -
                                g.Where(x=>x.side==sell).Sum(x=>x.qty)) / 10m)
                    .Append(0m);
                var ordered = values.Where(d=>side==unknown || (side==buy ? d>=0 : d<=0))
                    .OrderByDescending(d=>Math.Abs(d)).ThenByDescending(d=>d);
                double expected = (double)ordered.First();
                Check(expected.Equals(got[i]), $"Mismatch at {i} for {w}/{p}, {days}, {reset}, {side}");
            }
        }
    }
}
Console.WriteLine($"MaxAccumulatedQuantDeltaQuantHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
