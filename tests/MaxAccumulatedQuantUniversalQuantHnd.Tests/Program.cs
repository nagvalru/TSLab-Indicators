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
var peak = new MaxAccumulatedQuantUniversalQuantHnd { Context = ctx };
Check(peak.OutDirection == unknown && peak.InDirection == TradeDirection.Unknown && peak.NewDayReset && peak.UseDayNotBars, "Defaults");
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
peak.InDirection = (TradeDirection)71;
Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [], []));
peak.InDirection = sell;
peak.OutDirection = (TradeDirection)71;
Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [], []));
peak.OutDirection = buy;
peak.UseDayNotBars = false;
var tape = new ITrade[][] {
    [Fill(81920, 6, sell), Fill(81880, 6, sell), Fill(81840, 100, buy),
     Fill(81890, 10, buy), Fill(81920, 25, buy)], [],
    [Fill(81920, 2, sell)], [Fill(81880, 2, sell)], [Fill(81820, 3, unknown)], []
};
var dates = Enumerable.Range(0, tape.Length).Select(i => origin.AddMinutes(i)).ToArray();
var sample = Source(1, dates, tape, tick: 10, lot: 1);
groups.Execute(feeder.Execute(sample), [2.5]);
Check(peak.Execute(sample, [2, 1], [4, 1]).SequenceEqual(new double[] {10,10,25,10,0,0}), "Tie, empty bar and reset");
Array.Reverse(tape[0]);
groups.Execute(feeder.Execute(sample), [2]);
Check(peak.Execute(sample, [2.5], [4])[0] == 10, "Tie independent of trade order");
peak.InDirection = peak.OutDirection = unknown;
Check(peak.Execute(sample,[1.5],[4]).SequenceEqual(new double[] {100,100,100,100,3,3}), "Include unknown volume in total");
Throws<InvalidOperationException>(() => peak.Execute(sample,[3],[]));
var merged = Source(3, [dates[0],dates[3]],null,[(0,2),(3,5)],tick:10,lot:1);
merge.Execute(sample,merged,[2]);
peak.InDirection = sell;
peak.OutDirection = buy;
Check(peak.Execute(merged,[2],[2]).SequenceEqual(new double[]{25,10}), "Compressed input");
feeder.Execute(sample);
Throws<InvalidOperationException>(() => peak.Execute(merged,[2],[]));
Throws<InvalidOperationException>(() => peak.Execute(sample,[2],[]));
groups.Execute(sample, [2]);
var copy = peak.Execute(sample,[2],[4]);
tape[0][4] = Fill(81920, 99, sell);
groups.Execute(feeder.Execute(sample), [2]);
var changed = peak.Execute(sample,[2],[4]);
Check(changed[0] == 25 && copy[0] == 10 && copy.Skip(4).SequenceEqual(changed.Skip(4)), "History revision");
var small = Source(1, dates[..3], [
    [Fill(1, 5, buy), Fill(-1, 5, buy), Fill(-1, 80, sell)],
    [Fill(-1, 2.5, sell)], [Fill(0, 1.25, buy)]
], tick: 1, lot: 10);
peak.InDirection = buy;
peak.OutDirection = sell;
groups.Execute(feeder.Execute(small), [1]);
Check(peak.Execute(small,[1],[2]).SequenceEqual(new[] { 8d, 8.25, 0 }), "Other side grows, ranking unchanged");
var shifts = Source(1, dates, [
    [Fill(1, 10, sell), Fill(0, 200, unknown)], [Fill(-1, 9, buy)],
    [Fill(1, 10, buy)], [Fill(1, 9, unknown)], [Fill(-1, 1, buy)], [Fill(0, 12, buy)]
], tick: 1, lot: 1);
groups.Execute(feeder.Execute(shifts), [1]);
peak.OutDirection = unknown;
Check(peak.Execute(shifts,[1],[6]).SequenceEqual(new double[] {0,9,20,29,10,212}), "No buys, then ties and switches");
var rng = new Random(480);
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
    foreach (var output in sides)
    {
        peak.InDirection = side;
        peak.OutDirection = output;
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
                    .Select(g=>new
                    {
                        Price = g.Key,
                        Score = g.Where(x=>side==unknown || side==x.side).Sum(x=>x.qty),
                        Result = g.Where(x=>output==unknown || output==x.side).Sum(x=>x.qty)
                    });
                var first = values.Where(g=>g.Score>0).OrderByDescending(g=>g.Score).ThenBy(g=>g.Price).FirstOrDefault();
                double expected = (double)((first?.Result ?? 0)/10m);
                Check(expected.Equals(got[i]), $"Mismatch at {i} for {w}/{p}, {days}, {reset}, {side}, {output}");
            }
        }
    }
}
Console.WriteLine($"MaxAccumulatedQuantUniversalQuantHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
