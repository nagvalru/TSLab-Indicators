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
static ISecurity Source(double tick, double lot, DateTime[] dates, ITrade[][] trades, bool daily = false)
{
    var bars = dates.Select(date => Stub<IDataBar>(m => m.Name == "get_Date"
        ? date : throw new NotSupportedException(m.Name))).ToArray();
    var instrument = DispatchProxy.Create<ISecurity, MarketData>();
    ((MarketData)(object)instrument).Read = (m, args) => m.Name switch
    {
        "get_Bars" => bars,
        "get_Tick" => tick,
        "get_LotSize" => Convert.ChangeType(lot, m.ReturnType),
        "get_IntervalBase" => daily ? DataIntervals.DAYS : DataIntervals.MINUTE,
        "GetTrades" => trades[(int)args[0]!],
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
var start = new DateTime(2026, 12, 22, 10, 0, 0);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var empty = Bars(1, 1);
Throws<ArgumentNullException>(() => groups.Execute(null!, []));
Throws<ArgumentNullException>(() => groups.Execute(empty, null!));
Throws<ArgumentNullException>(() => new ClasteredBarsHnd().Execute(empty, [1]));
Throws<ArgumentNullException>(() => ClasteredBarsHnd.Read(null!, empty, 1));
Throws<ArgumentNullException>(() => ClasteredBarsHnd.Read(ctx, null!, 1));
Check(ClasteredBarsHnd.Read(ctx, empty, 1) == null, "Before calculation");
groups.Execute(feeder.Execute(empty), []);
Check(ClasteredBarsHnd.Read(ctx, empty, 1)!.Count == 0, "Empty series");
var tape = new ITrade[][] {
    [Fill(120, 10, buy), Fill(120, 8, sell), Fill(130, 2, unknown), Fill(140, 3, buy), Fill(150, 23, sell)],
    [], [Fill(120, 6, sell)]
};
var src = Bars(10, 10, tape);
Throws<InvalidOperationException>(() => groups.Execute(src, [2]));
feeder.Execute(src);
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, (double)int.MaxValue + 1 })
{
    Throws<ArgumentOutOfRangeException>(() => groups.Execute(src, [bad]));
    Throws<ArgumentOutOfRangeException>(() => ClasteredBarsHnd.Read(ctx, src, bad));
}
var baseRows = BaseClasterizatorHnd.Read(ctx, src)!;
Check(ReferenceEquals(src, groups.Execute(src, [])), "Same instrument");
Check(ReferenceEquals(ClasteredBarsHnd.Read(ctx, src, 1), baseRows), "Empty width defaults to one tick");
Check(ClasteredBarsHnd.Read(ctx, src, 2) == null, "Width has not run yet");
foreach (var (w, n) in new (double, int)[] {
    (-2,1), (0,1), (1,1), (1.4,1), (1.5,2), (2.5,2), (3.5,4), (4.5,4), (5.5,6),
    (Math.BitDecrement(2.5),2), (Math.BitIncrement(2.5),3), (10,10), (int.MaxValue,int.MaxValue) })
{
    groups.Execute(src, [w, 99, double.NaN]);
    var row = ClasteredBarsHnd.Read(ctx, src, w)!;
    Check(ReferenceEquals(row, ClasteredBarsHnd.Read(ctx, src, n)), "Same rounded width");
    Check(row.Count == 3 && row[1].Levels.Count == 0 && row[1].Date == start.AddDays(1), "Empty bar");
    Check(row[2].Levels.Values.Single().Sell == .6m, "Reset at each bar");
    Check(row[0].Levels.Values.Sum(v => v.Buy) == 1.3m && row[0].Levels.Values.Sum(v => v.Sell) == 3.1m
        && row[0].Levels.Values.Sum(v => v.Unknown) == .2m, "Lot conversion only once");
}
var first = ClasteredBarsHnd.Read(ctx, src, 3)!;
Check(first[0].Levels[120] == new BaseClasterizatorHnd.Volume(1.3m, .8m, .2m) && first[0].Levels[150].Sell == 2.3m, "Exact boundaries");
Check(ClasteredBarsHnd.Read(ctx, src, 2)![0].Levels[120].Buy == 1, "Widths coexist");
Throws<NotSupportedException>(() => ((IList<BaseClasterizatorHnd.Bar>)first).Clear());
Throws<NotSupportedException>(() => ((IDictionary<decimal, BaseClasterizatorHnd.Volume>)first[0].Levels).Clear());
var other = Bars(10, 10, [Fill(120, 123, sell)], [], []);
groups.Execute(feeder.Execute(other), [3]);
Check(ClasteredBarsHnd.Read(ctx, other, 3)![0].Levels[120].Sell == 12.3m, "Separate streams");
Check(ClasteredBarsHnd.Read(Local(), src, 3) == null, "Separate scripts");
Check(ReferenceEquals(first, ClasteredBarsHnd.Read(ctx, src, 3)), "Retain first stream");
tape[0][0] = Fill(120, 10, sell);
feeder.Execute(src);
Check(ClasteredBarsHnd.Read(ctx, src, 3) == null && ClasteredBarsHnd.Read(ctx, src, 2) == null, "No stale results");
groups.Execute(src, [3]);
var changed = ClasteredBarsHnd.Read(ctx, src, 3)!;
Check(first[0].Levels[120].Buy == 1.3m && changed[0].Levels[120].Buy == .3m && changed[0].Levels[120].Sell == 1.8m, "Correction");
var edge = Bars(.1, 1, [Fill(-.2, 1, sell), Fill(Math.BitDecrement(-.2), 9, buy),
    Fill(0, 8, unknown), Fill(.2, 3, buy), Fill(Math.BitDecrement(.2), 2, buy),
    Fill(Math.BitIncrement(.2), 1, buy), Fill(47500.2, .003, sell)]);
groups.Execute(feeder.Execute(edge), [2]);
var levels = ClasteredBarsHnd.Read(ctx, edge, 2)![0].Levels;
Check(levels.Count == 5 && levels[-.4m].Buy == 9 && levels[-.2m].Sell == 1, "Negative prices");
Check(levels[0].Unknown == 8 && levels[0].Buy == 2 && levels[.2m].Buy == 4 && levels[47500.2m].Sell == .003m, "Tick edges");

// Build expected groups on an independent integer grid, directly from fills.
var rng = new Random(475);
foreach (int step in new[] { 1, 5, 10, 100, 250, 1000 })
{
    var all = new List<ITrade[]>();
    var bars = new List<DateTime>();
    var raw = new List<(int tick, int side, int units)[]>();
    for (int i = 0; i < 165; i++)
    {
        bars.Add(start.AddHours(i));
        var samples = new List<(int, int, int)>();
        var trades = new List<ITrade>();
        for (int j = 0; j < i % 45; j++)
        {
            int bin = rng.Next(-35, 40), offset = rng.Next(100);
            double price = (double)((100 * bin + offset) * step / 10000m);
            int side = rng.Next(3), units = rng.Next(1, 500);
            trades.Add(Fill(price, units, side == 0 ? buy : side == 1 ? sell : unknown));
            samples.Add((bin, side, units));
        }
        all.Add(trades.ToArray());
        raw.Add(samples.ToArray());
    }
    var feed = Source(step / 100d, 10, bars.ToArray(), all.ToArray());
    feeder.Execute(feed);
    for (int width = 1; width <= 12; width++)
    {
        groups.Execute(feed, [width, 33]);
        var cached = ClasteredBarsHnd.Read(ctx, feed, width)!;
        for (int i = 0; i < all.Count; i++)
        {
            var row = cached[i];
            var expected = raw[i].GroupBy(x => (int)Math.Floor(x.tick / (double)width)).ToArray();
            Check(row.Date == bars[i] && row.Levels.Count == expected.Length, "Bar and range count");
            foreach (var range in expected)
            {
                var v = row.Levels[range.Key * width * step / 100m];
                decimal Sum(int side) => range.Where(x => x.side == side).Sum(x => x.units) / 10m;
                Check(v.Buy == Sum(0) && v.Sell == Sum(1) && v.Unknown == Sum(2), "Independent grouped volumes");
            }
        }
    }
}
Console.WriteLine($"ClasteredBarsHnd.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
