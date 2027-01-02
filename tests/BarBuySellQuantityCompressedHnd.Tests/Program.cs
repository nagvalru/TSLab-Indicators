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
var block = new BarBuySellQuantityCompressedHnd { Context = ctx };
var start = new DateTime(2026, 12, 22, 10, 0, 0);
Check(block.Direction == TradeDirection.Unknown, "Default mode");
Check(block.Execute(Source(1, []), Source(5, [])).Count == 0, "Empty input");
var times = Enumerable.Range(0, 6).Select(i => start.AddMinutes(i)).ToArray();
ITrade[][] trades = [
    [Fill(10, 30, TradeDirection.Buy), Fill(11, 6, TradeDirection.Sell)],
    [Fill(12, 20, TradeDirection.Buy), Fill(10, 5, TradeDirection.Unknown)],
    [],
    [Fill(10, 7, TradeDirection.Sell)],
    [Fill(10, 4, TradeDirection.Buy), Fill(10, 9, TradeDirection.Buy)],
    [Fill(12, 2, TradeDirection.Unknown)]];
var source = Source(1, times, trades);
var large = Source(5, [start, start.AddMinutes(5)], map: [(0, 4), (5, 5)]);
Throws<InvalidOperationException>(() => block.Execute(source, large));
feeder.Execute(source);
Check(block.Execute(source, large).SequenceEqual(new double[] { double.NaN, double.NaN, double.NaN, double.NaN, .5, .5 }), "Unknown only");
block.Direction = TradeDirection.Buy;
Check(block.Execute(source, large).SequenceEqual(new double[] { double.NaN, double.NaN, double.NaN, double.NaN, 6.3, 6.3 }), "Buy");
block.Direction = TradeDirection.Sell;
Check(block.Execute(source, large).SequenceEqual(new double[] { double.NaN, double.NaN, double.NaN, double.NaN, 1.3, 1.3 }), "Sell");
block.Direction = (TradeDirection)99;
Throws<ArgumentOutOfRangeException>(() => block.Execute(source, large));
block.Direction = TradeDirection.Buy;
Throws<ArgumentNullException>(() => block.Execute(null!, large));
Throws<ArgumentNullException>(() => block.Execute(source, null!));
Throws<ArgumentException>(() => block.Execute(source, source));
Throws<ArgumentException>(() => block.Execute(source, Source(5, [start], symbol:"OTHER")));
Throws<ArgumentException>(() => block.Execute(source, Source(5, [start], lot:1)));
Throws<ArgumentException>(() => block.Execute(source, Source(5, [start], tick:1)));
Throws<InvalidOperationException>(() => block.Execute(source, Source(5, [])));
Throws<InvalidOperationException>(() => block.Execute(source, Source(5, [start.AddMinutes(1)], map:[(0,5)])));
Throws<InvalidOperationException>(() => block.Execute(source, Source(5, [start], map:[(0,4)])));
foreach (var index in new[] { (0, 4), (1, 5), (3, 6), (3, 2), (4, 5), (-1, 5) })
    Throws<InvalidOperationException>(() => block.Execute(source,
        Source(5, [start.AddMinutes(-2), start.AddMinutes(3)], map:[(0,2),index])));
var another = Source(1, times, trades);
Throws<InvalidOperationException>(() => block.Execute(another, large));
var shifted = Source(5, [start.AddMinutes(-2), start.AddMinutes(3)], map:[(0,2),(3,5)]);
Check(block.Execute(source, shifted).SequenceEqual(new double[] { double.NaN, double.NaN, 5, 5, 5, 5 }), "Shifted");
// When the scheduled closing minute is absent, its result is not backfilled.
var gapDates = new[] { times[0], times[1], times[5] };
var gap = Source(1, gapDates, [trades[0], trades[1], trades[4]]);
feeder.Execute(gap);
var sparse = Source(5, [times[0], times[5]], map:[(0,1),(2,2)]);
Check(block.Execute(gap, sparse).SequenceEqual(new[] { double.NaN, double.NaN, 5d }), "Gap");
var head = Source(1, gapDates[..2], trades[..2]);
feeder.Execute(head);
Check(block.Execute(head, Source(5, [times[0]], map:[(0,1)])).All(double.IsNaN), "Incomplete head");
var noPrints = Source(1, times, Enumerable.Range(0,6).Select(_ => Array.Empty<ITrade>()).ToArray());
feeder.Execute(noPrints);
Check(block.Execute(noPrints, large).Skip(4).SequenceEqual(new[] {0d, 0d}), "Zero, not missing");
var late = Source(1, times[1..], trades[1..]);
feeder.Execute(late);
Check(block.Execute(late, Source(5, [times[0], times[5]], map:[(0,3),(4,4)]))
    .SequenceEqual(new[] { double.NaN, double.NaN, double.NaN, 3.3, 3.3 }), "Start inside a group");
var rng = new Random(488);
var sides = new[] { TradeDirection.Buy, TradeDirection.Sell, TradeDirection.Unknown };
var dates = Enumerable.Range(0, 400).Select(i => start.AddMinutes(i + 3 * (i / 11) + 1100 * (i / 200))).ToArray();
var tape = dates.Select(_ => Enumerable.Range(0, rng.Next(0, 10))
    .Select(j => Fill(rng.Next(-8, 8), rng.Next(1, 2000) / 1000d, sides[rng.Next(3)])).ToArray()).ToArray();
foreach (var mins in new[] { 2, 5, 15, 60 })
foreach (int offset in new[] { 0, 1 })
{
    int Group(int i) => ((int)(dates[i] - start).TotalMinutes + offset) / mins;
    var keys = Enumerable.Range(0, dates.Length).GroupBy(Group).ToArray();
    double[] Run(int n, int lot, TradeDirection direction)
    {
        var ranges = keys.Where(g => g.First() < n).ToArray();
        var input = Source(1, dates[..n], tape[..n], lot:lot);
        feeder.Execute(input);
        var higher = Source(mins, ranges.Select(g => start.AddMinutes(g.Key * mins - offset)).ToArray(),
            map:ranges.Select(g => (g.First(), Math.Min(n - 1, g.Last()))).ToArray(), lot:lot);
        block.Direction = direction;
        return block.Execute(input, higher).ToArray();
    }
    foreach (var side in sides)
    foreach (int lot in new[] { 1, 10, 100 })
    {
        var full = Run(dates.Length, lot, side);
        // Direct, time-based reference. Count only those trades whose group
        // has already ended by this source bar's close.
        for (int i = 0; i < full.Length; ++i)
        {
            int lastComplete = ((int)(dates[i] - start).TotalMinutes + 1 + offset) / mins - 1;
            var known = keys.LastOrDefault(g => g.Key <= lastComplete);
            double expected = known is null ? double.NaN :
                (double)(known.SelectMany(k => tape[k]).Where(tr => tr.Direction == side)
                    .Sum(tr => (decimal)tr.Quantity) / lot);
            Check(full[i].Equals(expected), $"Mismatch {mins}, {offset}, {side}, {lot}, {i}");
        }
        foreach (int n in new[] { 1, 2, 3, 7, 45, 202, 399 })
            Check(full.Take(n).SequenceEqual(Run(n, lot, side)), "Growing prefix");
    }
}
Console.WriteLine($"BarBuySellQuantityCompressedHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
