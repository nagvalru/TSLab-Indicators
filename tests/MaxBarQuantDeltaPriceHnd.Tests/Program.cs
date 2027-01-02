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
var peak = new MaxBarQuantDeltaPriceHnd { Context = ctx };
Check(peak.Direction == unknown, "Default mode");
Throws<ArgumentNullException>(() => peak.Execute(null!, []));
Throws<ArgumentNullException>(() => peak.Execute(empty, null!));
Throws<ArgumentNullException>(() => new MaxBarQuantDeltaPriceHnd().Execute(empty, []));
Throws<InvalidOperationException>(() => peak.Execute(empty, []));
groups.Execute(feeder.Execute(empty), []);
Check(peak.Execute(empty, []).Count == 0, "Empty input");
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, 2147483647.5 })
    Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, [bad]));
peak.Direction = (TradeDirection)71;
Throws<ArgumentOutOfRangeException>(() => peak.Execute(empty, []));
var tape = new ITrade[][] {
    [Fill(81940, 6, buy), Fill(81950, 1, sell), Fill(81880, 1, buy), Fill(81880, 3, sell)],
    [Fill(81940, 8, buy), Fill(81950, 5, sell), Fill(81920, 20, buy), Fill(81920, 17, sell),
     Fill(81960, 14, sell), Fill(81820, 200, unknown)],
    [Fill(40, 10, buy), Fill(-20, 10, sell), Fill(20, 10, buy)], [],
    [Fill(0, 3, sell), Fill(10, 3, buy)], [Fill(20, 3, unknown)],
    [Fill(-10, 3, buy), Fill(-20, 2, buy)], [Fill(0, 1.25, buy)],
    [Fill(80, 5, sell), Fill(40, 5, sell)]
};
var dates = Enumerable.Range(0, tape.Length).Select(i => origin.AddMinutes(i)).ToArray();
var sample = Source(1, dates, tape, tick: 10, lot: 1);
double nan = double.NaN;
var basic = new (TradeDirection dir, double[] prices)[] {
    (unknown,[81940,81960,20,nan,nan,nan,-20,0,40]),
    (buy,[81940,81920,20,nan,nan,nan,-20,0,nan]),
    (sell,[81880,81960,-20,nan,nan,nan,nan,nan,40])
};
foreach (bool reverse in new[]{false,true})
{
    if (reverse) foreach (var trades in tape) Array.Reverse(trades);
    groups.Execute(feeder.Execute(sample), [2.5]);
    foreach (var (dir, prices) in basic)
    {
        peak.Direction = dir;
        Check(peak.Execute(sample, [2,99]).SequenceEqual(prices), "Signs, ties, zero price, empty bars");
        Check(peak.Execute(sample, [2.5]).SequenceEqual(prices), "Width key");
    }
}
Throws<InvalidOperationException>(() => peak.Execute(sample,[3]));
var merged = Source(3, [dates[0],dates[3],dates[6]],null,[(0,2),(3,5),(6,8)],tick:10,lot:1);
merge.Execute(sample,merged,[2]);
peak.Direction = unknown;
Check(peak.Execute(merged,[2]).SequenceEqual(new double[]{81960,nan,-20}), "Compressed input");
feeder.Execute(sample);
Throws<InvalidOperationException>(() => peak.Execute(merged,[2]));
Throws<InvalidOperationException>(() => peak.Execute(sample,[2]));
groups.Execute(sample, [2]);
var copy = peak.Execute(sample,[2]);
tape[0][0] = Fill(81880, 99, sell);
groups.Execute(feeder.Execute(sample), [2]);
var changed = peak.Execute(sample,[2]);
Check(changed[0] == 81880 && copy[0] == 81940 && copy.Skip(1).SequenceEqual(changed.Skip(1)), "Only the edited bar changes");
var rng = new Random(481);
var sides = new[]{buy,sell,unknown};
for (int trial=0; trial<10; trial++)
{
    var times=Enumerable.Range(0,360).Select(i=>origin.AddMinutes(i).AddDays(i/90)).ToArray();
    var raw=times.Select((_,i)=>Enumerable.Range(0,i%9==0?0:rng.Next(1,17))
        .Select(j=>(tick:rng.Next(-18,20),qty:rng.Next(1,14),side:sides[rng.Next(3)])).ToArray()).ToArray();
    var source=Source(1,times,raw.Select(a=>a.Select(x=>Fill(x.tick/10d,x.qty,x.side)).ToArray()).ToArray());
    feeder.Execute(source);
    foreach (var (w,step) in new (double,int)[] {(-2,1),(0,1),(1,1),(1.5,2),(2.5,2),
        (Math.BitDecrement(2.5),2),(Math.BitIncrement(2.5),3),(3.5,4),(10,10),(2147483647.4,int.MaxValue)})
    {
        groups.Execute(source, [w]);
        foreach (var side in sides)
        {
            peak.Direction=side;
            var got=peak.Execute(source, [w,98]);
            Check(got.Count==times.Length,"Bar count");
            if (step==1) Check(got.SequenceEqual(peak.Execute(source, [])), "Empty width");
            for (int i=0;i<times.Length;i++)
            {
                // Work in integer contracts at tick indices, then convert the winning price to currency.
                var sorted=raw[i].GroupBy(x=>decimal.Floor((decimal)x.tick/step)*step)
                    .Select(g=>(level:g.Key,d:g.Sum(x=>x.side==buy?x.qty:x.side==sell?-x.qty:0)))
                    .Where(x=>x.d!=0 && (side==unknown || (side==buy?x.d>0:x.d<0)))
                    .OrderByDescending(x=>Math.Abs(x.d)).ThenByDescending(x=>x.d).ThenBy(x=>x.level);
                double expected=sorted.Select(x=>(double)(x.level/10m)).DefaultIfEmpty(nan).First();
                Check(expected.Equals(got[i]), $"Mismatch at {trial}/{i} for {w}/{side}: {expected} vs {got[i]}");
            }
        }
    }
}
Console.WriteLine($"MaxBarQuantDeltaPriceHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
