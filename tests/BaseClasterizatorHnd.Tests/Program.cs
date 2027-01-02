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
var handler = new BaseClasterizatorHnd { Context = ctx };
var start = new DateTime(2026, 12, 22, 8, 15, 0);
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var empty = Bars(1, 1);
Throws<ArgumentNullException>(() => handler.Execute(null!));
Throws<ArgumentNullException>(() => new BaseClasterizatorHnd().Execute(empty));
Throws<ArgumentNullException>(() => BaseClasterizatorHnd.Read(ctx, null!));
Throws<ArgumentNullException>(() => BaseClasterizatorHnd.Read(null!, empty));
Check(BaseClasterizatorHnd.Read(ctx, empty) == null, "Before calculation");
Check(ReferenceEquals(empty, handler.Execute(empty)), "Empty stream");
Check(BaseClasterizatorHnd.Read(ctx, empty)!.Count == 0, "Empty cache");
Throws<ArgumentException>(() => handler.Execute(Bars(0, 1)));
Throws<ArgumentException>(() => handler.Execute(Bars(-1, 1)));
Throws<ArgumentException>(() => handler.Execute(Bars(double.NaN, 1)));
Throws<ArgumentException>(() => handler.Execute(Bars(1, 0)));
var input = new ITrade[][] {
    [Fill(120, 10, buy), Fill(120, 8, sell), Fill(120, 2, unknown), Fill(121, 3, buy), Fill(130, 23, sell)],
    [], [Fill(120, 6, sell)]
};
var src = Bars(10, 10, input);
Check(ReferenceEquals(src, handler.Execute(src)), "Source identity");
var first = BaseClasterizatorHnd.Read(ctx, src)!;
Check(first.Count == 3 && first[1].Levels.Count == 0 && first[2].Levels[120].Sell == .6m, "Bar isolation");
Check(first[0].Levels.Count == 2 && first[0].Levels[120] == new BaseClasterizatorHnd.Volume(1.3m, .8m, .2m), "Sides");
Check(first[0].Levels[130].Sell == 2.3m && first[1].Date == start.AddDays(1), "Date and next tick");
Throws<NotSupportedException>(() => ((IList<BaseClasterizatorHnd.Bar>)first).Clear());
Throws<NotSupportedException>(() => ((IDictionary<decimal, BaseClasterizatorHnd.Volume>)first[0].Levels).Clear());
var other = Bars(10, 10, [Fill(120, 123, sell)], [], []);
handler.Execute(other);
Check(BaseClasterizatorHnd.Read(ctx, other)![0].Levels[120].Sell == 12.3m, "Separate streams");
Check(BaseClasterizatorHnd.Read(Local(), src) == null, "Separate scripts");
Check(ReferenceEquals(first, BaseClasterizatorHnd.Read(ctx, src)), "Retain first stream");
input[0][0] = Fill(120, 10, sell);
handler.Execute(src);
var changed = BaseClasterizatorHnd.Read(ctx, src)!;
Check(first[0].Levels[120].Buy == 1.3m && changed[0].Levels[120].Buy == .3m && changed[0].Levels[120].Sell == 1.8m, "Direction edit");
input[2] = [Fill(100, double.MaxValue, buy)];
Throws<OverflowException>(() => handler.Execute(src));
Check(ReferenceEquals(changed, BaseClasterizatorHnd.Read(ctx, src)), "No partial write");
var p = Bars(.1, 1, [Fill(-.1, 1, sell), Fill(Math.BitDecrement(-.1), 9, buy),
    Fill(0, 8, unknown), Fill(.1, 3, buy), Fill(Math.BitDecrement(.1), 2, buy),
    Fill(Math.BitIncrement(.1), 1, buy), Fill(47500.1, .003, sell),
    Fill(5, 0, sell), Fill(6, -1, buy), Fill(7, double.NaN, unknown), Fill(double.NaN, 5, buy)]);
handler.Execute(p);
var levels = BaseClasterizatorHnd.Read(ctx, p)![0].Levels;
Check(levels.Count == 5 && levels[-.2m].Buy == 9 && levels[-.1m].Sell == 1, "Negative prices");
Check(levels[0].Unknown == 8 && levels[0].Buy == 2 && levels[.1m].Buy == 4 && levels[47500.1m].Sell == .003m, "Tick edges");
var thirds = Bars(1, 3, [Fill(0, 1, buy), Fill(0, 1, buy), Fill(0, 1, buy)]);
handler.Execute(thirds);
Check(BaseClasterizatorHnd.Read(ctx, thirds)![0].Levels[0].Buy == 1, "Sum before converting to lots");

// Independent integer grid: every trade is a multiple of one hundredth of a tick.
var rng = new Random(474);
foreach (int step in new[] { 1, 5, 10, 100, 250, 1000 })
{
    var tape = new List<ITrade[]>();
    var bars = new List<DateTime>();
    var gold = new List<Dictionary<decimal, decimal[]>>();
    for (int i = 0; i < 165; i++)
    {
        bars.Add(start.AddHours(i));
        var expected = new Dictionary<decimal, decimal[]>();
        var trades = new List<ITrade>();
        for (int j = 0; j < i % 45; j++)
        {
            int bin = rng.Next(-14, 14), offset = rng.Next(100);
            decimal price = (100 * bin + offset) * step / 10000m, lower = bin * step / 100m;
            int side = rng.Next(3), units = rng.Next(1, 500);
            trades.Add(Fill((double)price, units, side == 0 ? buy : side == 1 ? sell : unknown));
            if (!expected.ContainsKey(lower)) expected.Add(lower, new decimal[3]);
            expected[lower][side] += units / 10m;
        }
        tape.Add(trades.ToArray());
        gold.Add(expected);
    }
    var feed = Source(step / 100d, 10, bars.ToArray(), tape.ToArray());
    handler.Execute(feed);
    var snapshot = BaseClasterizatorHnd.Read(ctx, feed)!;
    new Clasterizator { Context = ctx }.Execute(feed, [1]);
    var raw = Clasterizator.Read(ctx, feed, 1)!;
    new ClasterVolume { Context = ctx }.Execute(feed, [1]);
    var volume = ClasterVolume.Read(ctx, feed, 1)!;
    for (int i = 0; i < tape.Count; i++)
    {
        var row = snapshot[i];
        Check(row.Date == bars[i] && row.Levels.Count == gold[i].Count && raw[i].Count == gold[i].Count, "Bar");
        foreach (var (price, expected) in gold[i])
        {
            var v = row.Levels[price];
            Check(v.Buy == expected[0] && v.Sell == expected[1] && v.Unknown == expected[2], "Independent levels");
            Check(volume[i][price] == v.Buy + v.Sell + v.Unknown, "Total");
            Check(raw[i][price].Where(t => t.Direction == buy).Sum(t => (decimal)t.Quantity) == v.Buy * 10, "Buy");
            Check(raw[i][price].Where(t => t.Direction == sell).Sum(t => (decimal)t.Quantity) == v.Sell * 10, "Sell");
        }
    }
}
Console.WriteLine($"BaseClasterizatorHnd.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
