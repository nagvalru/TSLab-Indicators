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
var h = new ClasterVolume { Context = ctx };
var start = new DateTime(2026, 12, 22, 8, 15, 0);
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var empty = Bars(1, 1);
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Throws<ArgumentNullException>(() => h.Execute(empty, null!));
Check(ClasterVolume.Read(ctx, empty, 1) == null, "Before calculation");
Check(ReferenceEquals(empty, h.Execute(empty, [])), "Empty stream");
Check(ClasterVolume.Read(ctx, empty, 1)!.Count == 0, "Empty cache");
var first = Fill(120, 1, buy);
var unknownTrade = Fill(130, 9, unknown);
var input = new ITrade[][] {
    [first, Fill(150, 6, sell), unknownTrade, Fill(140, 0, buy), first],
    [], [Fill(120, 13, sell)]
};
var src = Bars(10, 1, input);
Check(ReferenceEquals(src, h.Execute(src, [3, 10, 7])), "Pass through the same security");
var saved = ClasterVolume.Read(ctx, src, 3)!;
Check(saved.Count == 3 && saved[1].Count == 0 && saved[2][120] == 13, "Separate bars");
Check(saved[0].Count == 2 && saved[0][120] == 11 && saved[0][150] == 6, "Repeated and unknown trades");
Throws<NotSupportedException>(() => ((IDictionary<decimal, decimal>)saved[0]).Clear());
Throws<NotSupportedException>(() => ((IList<IReadOnlyDictionary<decimal, decimal>>)saved).Clear());
Check(ClasterVolume.Read(Local(), src, 3) is null && ClasterVolume.Read(ctx, src, 1) is null, "Isolated keys");
h.Execute(src, []);
var one = ClasterVolume.Read(ctx, src, 0)!;
Check(one[0].Count == 3 && ReferenceEquals(one, ClasterVolume.Read(ctx, src, .2)), "Empty and subunit width");
Check(ReferenceEquals(ClasterVolume.Read(ctx, src, 3), saved), "Second width does not replace the first");
var other = Bars(10, 1, input);
Check(ClasterVolume.Read(ctx, other, 3) is null, "Different stream");
h.Execute(other, [3]);
input[0] = [Fill(190, 3, sell)];
h.Execute(src, [3]);
Check(saved[0][120] == 11 && ClasterVolume.Read(ctx, src, 3)![0][180] == 3
    && ClasterVolume.Read(ctx, other, 3)![0].ContainsKey(120), "Rebuild and preserve prior results");
h.Execute(other, [-2]);
Check(ClasterVolume.Read(ctx, other, 1)![0].ContainsKey(190), "Negative width");
var edge = Bars(.1, 10, [Fill(.3, 4, buy), Fill(Math.BitDecrement(.3), 9, sell), Fill(Math.BitIncrement(.3), 3, buy),
    Fill(-.3, 5, sell), Fill(Math.BitDecrement(-.3), 6, buy), Fill(double.NaN, 1, buy), Fill(double.PositiveInfinity, 8, sell)]);
h.Execute(edge, [3]);
var e = ClasterVolume.Read(ctx, edge, 3)![0];
Check(e.Count == 4 && e[0] == .9m && e[.3m] == .7m && e[-.3m] == .5m && e[-.6m] == .6m, "Exact boundaries");
var precision = Bars(1, 1, [Fill(1, 16777216, buy), Fill(1, 1, sell)],
    [Fill(1, .1, buy), Fill(1, .2, unknown)], [Fill(2, 0, buy), Fill(3, -1, sell), Fill(4, double.NaN, sell)],
    [Fill(100, 8, buy), Fill(100, 1, sell), Fill(100, 2, sell), Fill(100, 300, unknown)]);
h.Execute(precision, [1]);
var exact = ClasterVolume.Read(ctx, precision, 1)!;
Check(exact[0][1] == 16777217 && exact[1][1] == .3m && exact[2].Count == 0 && exact[3][100] == 311, "Volume precision");
var example = Bars(10, 1, [Fill(120, 8, buy), Fill(140, 3, sell), Fill(150, 2, sell)]);
h.Execute(example, [3]);
var levels = ClasterVolume.Read(ctx, example, 3)![0];
Check(levels.Count == 2 && levels[120] == 11 && levels[150] == 2, "Article example");
Throws<ArgumentException>(() => h.Execute(Bars(1, 0), []));
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
    Throws<ArgumentOutOfRangeException>(() => h.Execute(src, [bad]));
Throws<ArgumentException>(() => h.Execute(Bars(0, 1), []));
var rng = new Random(471);
var rows = Enumerable.Range(0, 301).Select(i => Enumerable.Range(0, rng.Next(45))
    .Select(j => (tick: rng.Next(-30, 30), units: rng.Next(1, 300), sign: rng.Next(-1, 2))).ToArray()).ToArray();
var tape = rows.Select(row => row.Select(x =>
    Fill(x.tick / 10.0, x.units, x.sign == 1 ? buy : x.sign == -1 ? sell : unknown)).ToArray()).ToArray();
var stream = Bars(.1, 10, tape);
foreach (double width in new[] { .1, 1, 1.5, 3, 5, 10, 21, 100 })
{
    h.Execute(stream, [width, 7]);
    var cached = ClasterVolume.Read(ctx, stream, width)!;
    double steps = Math.Max(1, width);
    var lists = new Clasterizator { Context = ctx };
    lists.Execute(stream, [width]);
    var groupsByPrice = Clasterizator.Read(ctx, stream, width)!;
    var counts = new ClastersCount().Execute(stream, [width], [10]);
    for (int i = 0; i < rows.Length; i++)
    {
        var groups = rows[i].GroupBy(x => Math.Floor(x.tick / steps)).ToArray();
        Check(groups.Length == cached[i].Count && groups.Length == groupsByPrice[i].Count, "Row count");
        Check(counts[i] == cached[i].Values.Count(amount => amount >= 10), "Minimum volume");
        foreach (var group in groups)
        {
            decimal lower = (decimal)group.Key * (decimal)steps / 10;
            decimal actual = cached[i][lower];
            Check(actual == group.Sum(x => x.units) / 10m, "Volume in lots");
            Check(actual == groupsByPrice[i][lower].Sum(x => (decimal)x.Quantity) / 10, "Grouped volume");
        }
    }
}

Console.WriteLine($"ClasterVolume.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
