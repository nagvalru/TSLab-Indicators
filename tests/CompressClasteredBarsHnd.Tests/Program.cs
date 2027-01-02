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
var higher = Source(5, [], null, []);
Throws<ArgumentNullException>(() => merge.Execute(null!, higher, []));
Throws<ArgumentNullException>(() => merge.Execute(empty, null!, []));
Throws<ArgumentNullException>(() => merge.Execute(empty, higher, null!));
Throws<ArgumentNullException>(() => new CompressClasteredBarsHnd().Execute(empty, higher, []));
Throws<InvalidOperationException>(() => merge.Execute(empty, higher, []));
Throws<ArgumentException>(() => merge.Execute(empty, Source(5, [], symbol: "SBER"), []));
Throws<ArgumentException>(() => merge.Execute(empty, Source(5, [], tick: 1), []));
Throws<ArgumentException>(() => merge.Execute(empty, Source(5, [], lot: 1), []));
Throws<ArgumentException>(() => merge.Execute(empty, empty, []));
Throws<ArgumentException>(() => merge.Execute(higher, empty, []));
groups.Execute(feeder.Execute(empty), []);
Check(ReferenceEquals(merge.Execute(empty, higher, []), higher), "Return target");
Check(ClasteredBarsHnd.Read(ctx, higher, 1)!.Count == 0, "Empty input");
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, (double)int.MaxValue + 1 })
    Throws<ArgumentOutOfRangeException>(() => merge.Execute(empty, higher, [bad]));

var originalDates = new[] { origin.AddMinutes(1), origin.AddMinutes(4), origin.AddMinutes(5), origin.AddMinutes(11) };
var tape = new ITrade[][] {
    [Fill(1, 10, buy), Fill(1.1, 4, unknown)], [Fill(1.1, 5, buy), Fill(1, 2, sell)],
    [], [Fill(1.2, 20, sell)]
};
var initial = Source(1, originalDates, tape);
var stamps = new[] { origin, origin.AddMinutes(5), origin.AddMinutes(10) };
var target = Source(5, stamps, map: [(0, 1), (2, 2), (3, 3)]);
feeder.Execute(initial);
Throws<InvalidOperationException>(() => merge.Execute(initial, target, [2]));
groups.Execute(initial, [2]);
Throws<InvalidOperationException>(() => merge.Execute(initial, target, [4]));
foreach (var map in new (int, int)[][] { [(-1, 1)], [(1, 3)], [(0, 4)], [(0, 0), (1, 0)], [(0, 1), (1, 3)], [(0, 0), (2, 3)], [(0, 2)], [] })
{
    var broken = Source(5, stamps.Take(map.Length).ToArray(), map: map);
    Throws<InvalidOperationException>(() => merge.Execute(initial, broken, [2]));
    Check(ClasteredBarsHnd.Read(ctx, broken, 2) == null, "No partially published table");
}
foreach (double width in new[] { -1d, 0, 1, 1.5, Math.BitDecrement(2.5), 2.5, Math.BitIncrement(2.5), 3.5, int.MaxValue })
{
    groups.Execute(initial, [width, 25]);
    merge.Execute(initial, target, [width, 99, double.NaN]);
    var expected = Math.Max(1, Math.Round(width));
    var rows = ClasteredBarsHnd.Read(ctx, target, expected)!;
    Check(rows.Count == 3 && rows[0].Date == origin && rows[1].Levels.Count == 0, "Partial and empty");
    Check(rows[0].Levels.Values.Sum(v => v.Buy) == 1.5m &&
          rows[0].Levels.Values.Sum(v => v.Sell) == .2m &&
          rows[0].Levels.Values.Sum(v => v.Unknown) == .4m, "Total in lots");
    Check(rows[2].Levels.Values.Single().Sell == 2m, "Last inclusive");
}
var saved = ClasteredBarsHnd.Read(ctx, target, 2)!;
Check(saved[0].Levels[1] == new BaseClasterizatorHnd.Volume(1.5m, .2m, .4m), "Cluster sums");
Throws<NotSupportedException>(() => ((IList<BaseClasterizatorHnd.Bar>)saved).Clear());
Throws<NotSupportedException>(() => ((IDictionary<decimal, BaseClasterizatorHnd.Volume>)saved[0].Levels).Clear());
var final = Source(15, [origin], map: [(0, 2)]);
merge.Execute(target, final, [2]);
Check(ClasteredBarsHnd.Read(ctx, final, 2)![0].Levels[1.2m].Sell == 2, "Two successive compressions");
Check(ClasteredBarsHnd.Read(Local(), target, 2) == null, "Isolated context");
tape[0][0] = Fill(1, 10, sell);
feeder.Execute(initial);
Check(ClasteredBarsHnd.Read(ctx, final, 2) == null && ClasteredBarsHnd.Read(ctx, target, 2) == null, "Invalidate downstream");
groups.Execute(initial, [2]);
Check(ClasteredBarsHnd.Read(ctx, target, 2) == null, "Wait for recompression");
merge.Execute(initial, target, [2]);
Check(saved[0].Levels[1].Buy == 1.5m && ClasteredBarsHnd.Read(ctx, target, 2)![0].Levels[1].Buy == .5m, "Correction");

// Independently bucket individual fills by their wall-clock minute and price tick.
// Use incomplete edges, gaps and a boundary at midnight.
var random = new Random(476);
foreach (int period in new[] { 2, 3, 5, 15, 30, 60 })
foreach (int offset in new[] { 0, 1, period - 1 })
{
    var minutes = Enumerable.Range(2, 901).Where(i => i % 11 != 0 && i % 17 != 0).ToArray();
    var times = minutes.Select(m => origin.AddMinutes(m)).ToArray();
    var fills = new List<(int bucket, int level, int side, int quantity)>();
    var batch = new List<ITrade[]>();
    foreach (var m in minutes)
    {
        var items = new List<ITrade>();
        for (int j = 0; j < m % 9; j++)
        {
            int price = random.Next(-27, 38), direction = random.Next(3), quantity = random.Next(1, 77);
            int bucket = (int)Math.Floor((m - offset) / (double)period) * period + offset;
            fills.Add((bucket, price, direction, quantity));
            items.Add(Fill(price / 10d, quantity, direction == 0 ? buy : direction == 1 ? sell : unknown));
        }
        batch.Add(items.ToArray());
    }
    var ranges = Enumerable.Range(0, minutes.Length).GroupBy(i => (int)Math.Floor((minutes[i] - offset) / (double)period)).ToArray();
    var dates = ranges.Select(g => origin.AddMinutes(g.Key * period + offset)).ToArray();
    var smaller = Source(1, times, batch.ToArray());
    var larger = Source(period, dates, map: ranges.Select(g => (g.First(), g.Last())).ToArray());
    feeder.Execute(smaller);
    foreach (int width in new[] { 1, 2, 5, 19, 1000 })
    {
        groups.Execute(smaller, [width]);
        merge.Execute(smaller, larger, [width]);
        var rows = ClasteredBarsHnd.Read(ctx, larger, width)!;
        var direct = fills.ToLookup(x => origin.AddMinutes(x.bucket));
        Check(rows.Count == dates.Length, "Bar count");
        for (int i = 0; i < rows.Count; i++)
        {
            var buckets = direct[dates[i]].GroupBy(x => (int)Math.Floor(x.level / (double)width)).ToArray();
            Check(rows[i].Date == dates[i] && rows[i].Levels.Count == buckets.Length, "Date and cluster count");
            foreach (var b in buckets)
            {
                var cell = rows[i].Levels[b.Key * width / 10m];
                decimal Sum(int side) => b.Where(x => x.side == side).Sum(x => x.quantity) / 10m;
                Check(cell.Buy == Sum(0) && cell.Sell == Sum(1) && cell.Unknown == Sum(2), "Direct volume by time and tick");
            }
        }
    }
}
Console.WriteLine($"CompressClasteredBarsHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
