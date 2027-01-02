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
var h = new ClasterBuySellDelta { Context = ctx };
Check(!h.UseTradesCount, "Volume by default");
var start = new DateTime(2026, 12, 22, 8, 15, 0);
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var empty = Bars(1, 1);
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Throws<ArgumentNullException>(() => h.Execute(empty, null!));
Check(ClasterBuySellDelta.Read(ctx, empty, 1, false) == null, "Before calculation");
Check(ReferenceEquals(empty, h.Execute(empty, [])), "Empty stream");
Check(ClasterBuySellDelta.Read(ctx, empty, 1, false)!.Count == 0, "Empty cache");
var input = new ITrade[][] {
    [Fill(100, 8, buy), Fill(101, 1, sell), Fill(103, 2, sell), Fill(102, 300, unknown), Fill(105, 3, sell), Fill(105, 3, buy)],
    [Fill(100, 4, sell), Fill(105, 9, unknown)], [], [Fill(100, 1.5, buy), Fill(100, .25, sell)]
};
var src = Bars(1, 1, input);
Check(ReferenceEquals(src, h.Execute(src, [5, 1, 7, 3])), "Security identity");
var first = ClasterBuySellDelta.Read(ctx, src, 5, false)!;
Check(first.Count == 4 && first[0].Count == 2 && first[0][100] == 5 && first[0][105] == 0, "By lots");
Check(first[1][100] == -4 && first[1][105] == 0 && first[2].Count == 0 && first[3][100] == 1.25m, "Each bar separate");
Check(ClasterBuySellDelta.Read(ctx, src, 5, true) == null, "Missing count");
Check(ClasterBuySellDelta.Read(Local(), src, 5, false) == null, "Separate context");
Check(ClasterBuySellDelta.Read(ctx, Bars(1, 1, input), 5, false) == null, "Separate stream");
Check(ClasterBuySellDelta.Read(ctx, src, 1, false) == null, "Separate width");
Throws<NotSupportedException>(() => ((IDictionary<decimal, decimal>)first[0])[100] = 77);
h.UseTradesCount = true;
h.Execute(src, [5]);
var count = ClasterBuySellDelta.Read(ctx, src, 5, true)!;
Check(count[0][100] == -1 && count[0][105] == 0 && count[1][100] == -1 && count[3][100] == 0, "By count");
Check(ReferenceEquals(first, ClasterBuySellDelta.Read(ctx, src, 5, false)), "Both modes present");
h.UseTradesCount = false;
input[0][0] = Fill(100, 9, buy);
h.Execute(src, [5]);
Check(first[0][100] == 5 && ClasterBuySellDelta.Read(ctx, src, 5, false)![0][100] == 6, "Replace snapshot");
Check(ReferenceEquals(count, ClasterBuySellDelta.Read(ctx, src, 5, true)), "Count not replaced");
var large = Bars(1, 1, [Fill(3, 16777216, buy), Fill(3, 1, buy), Fill(3, 16777216, sell)]);
h.Execute(large, []);
Check(ClasterBuySellDelta.Read(ctx, large, .5, false)![0][3] == 1, "Single lot preserved");
var edge = Bars(.1, 10, [Fill(.3, 4, buy), Fill(Math.BitDecrement(.3), 9, sell), Fill(Math.BitIncrement(.3), 3, buy),
    Fill(-.3, 5, sell), Fill(Math.BitDecrement(-.3), 6, buy), Fill(double.NaN, 1, buy)]);
h.Execute(edge, [3]);
var e = ClasterBuySellDelta.Read(ctx, edge, 3, false)![0];
Check(e.Count == 4 && e[0] == -.9m && e[.3m] == .7m && e[-.3m] == -.5m && e[-.6m] == .6m, "Price boundaries and lots");
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
    Throws<ArgumentOutOfRangeException>(() => h.Execute(src, [bad]));
Throws<ArgumentException>(() => h.Execute(Bars(0, 1), []));
Throws<ArgumentException>(() => h.Execute(Bars(1, 0), []));

var rng = new Random(468);
var rows = Enumerable.Range(0, 301).Select(i => Enumerable.Range(0, rng.Next(45))
    .Select(j => (tick: rng.Next(-30, 30), units: rng.Next(1, 300), sign: rng.Next(-1, 2))).ToArray()).ToArray();
var tape = rows.Select(row => row.Select(x =>
    Fill(x.tick / 10.0, x.units, x.sign == 1 ? buy : x.sign == -1 ? sell : unknown)).ToArray()).ToArray();
var stream = Bars(.1, 10, tape);
foreach (var byCount in new[] { false, true })
foreach (double width in new[] { .1, 1, 1.5, 3, 5, 10, 21, 100 })
{
    h.UseTradesCount = byCount;
    h.Execute(stream, [width, 7]);
    var cached = ClasterBuySellDelta.Read(ctx, stream, width, byCount)!;
    double steps = Math.Max(1, width);
    for (int i = 0; i < rows.Length; i++)
    {
        var groups = rows[i].GroupBy(x => Math.Floor(x.tick / steps)).ToArray();
        Check(groups.Length == cached[i].Count, "Row count");
        foreach (var group in groups)
        {
            decimal lower = (decimal)group.Key * (decimal)steps / 10;
            decimal expected = group.Sum(x => x.sign * (byCount ? 1m : x.units / 10m));
            Check(cached[i][lower] == expected, $"Bar {i}, width {width}, price {lower}");
        }
    }
}

Console.WriteLine($"ClasterBuySellDelta.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
