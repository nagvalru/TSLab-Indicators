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
var h = new Clasterizator { Context = ctx };
var start = new DateTime(2026, 12, 22, 8, 15, 0);
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var buy = TradeDirection.Buy;
var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var empty = Bars(1, 1);
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Throws<ArgumentNullException>(() => h.Execute(empty, null!));
Check(Clasterizator.Read(ctx, empty, 1) == null, "Before calculation");
Check(ReferenceEquals(empty, h.Execute(empty, [])), "Empty stream");
Check(Clasterizator.Read(ctx, empty, 1)!.Count == 0, "Empty cache");
var first = Fill(120, 1, buy);
var unknownTrade = Fill(130, 9, unknown);
var input = new ITrade[][] {
    [first, Fill(150, 6, sell), unknownTrade, Fill(140, 0, buy), first],
    [], [Fill(120, 13, sell)]
};
var src = Bars(10, 1, input);
Check(ReferenceEquals(src, h.Execute(src, [3, 10, 7])), "Pass through the same security");
var saved = Clasterizator.Read(ctx, src, 3)!;
Check(saved.Count == 3 && saved[1].Count == 0 && saved[2][120].Count == 1, "Bars");
Check(saved[0].Count == 2 && saved[0][120].Count == 4 && saved[0][150].Count == 1, "Price ranges");
Check(ReferenceEquals(first, saved[0][120][0]) && ReferenceEquals(unknownTrade, saved[0][120][1])
    && ReferenceEquals(first, saved[0][120][3]), "Identity, unknown direction and repeated trade");
Throws<NotSupportedException>(() => ((IList<ITrade>)saved[0][120]).Clear());
Throws<NotSupportedException>(() => ((IDictionary<decimal, IReadOnlyList<ITrade>>)saved[0]).Clear());
Throws<NotSupportedException>(() => ((IList<IReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>>)saved).Clear());
Check(Clasterizator.Read(Local(), src, 3) is null && Clasterizator.Read(ctx, src, 1) is null, "Isolated keys");
h.Execute(src, []);
var one = Clasterizator.Read(ctx, src, 0)!;
Check(one[0].Count == 4 && ReferenceEquals(one, Clasterizator.Read(ctx, src, .2)), "Empty and subunit width");
Check(ReferenceEquals(Clasterizator.Read(ctx, src, 3), saved), "Second width does not replace the first");
var other = Bars(10, 1, input);
Check(Clasterizator.Read(ctx, other, 3) is null, "Different stream");
h.Execute(other, [3]);
input[0] = [Fill(190, 3, sell)];
h.Execute(src, [3]);
Check(saved[0][120].Count == 4 && Clasterizator.Read(ctx, src, 3)![0][180].Count == 1
    && Clasterizator.Read(ctx, other, 3)![0].ContainsKey(120), "Rebuild and preserve prior lists");
h.Execute(other, [-2]);
Check(Clasterizator.Read(ctx, other, 1)![0].ContainsKey(190), "Negative width");
var edge = Bars(.1, 10, [Fill(.3, 4, buy), Fill(Math.BitDecrement(.3), 9, sell), Fill(Math.BitIncrement(.3), 3, buy),
    Fill(-.3, 5, sell), Fill(Math.BitDecrement(-.3), 6, buy), Fill(double.NaN, 1, buy), Fill(double.PositiveInfinity, 8, sell)]);
h.Execute(edge, [3]);
var e = Clasterizator.Read(ctx, edge, 3)![0];
Check(e.Count == 4 && e[0].Count == 1 && e[.3m].Count == 2 && e[-.3m].Count == 1 && e[-.6m].Count == 1, "Exact boundaries");
foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
    Throws<ArgumentOutOfRangeException>(() => h.Execute(src, [bad]));
Throws<ArgumentException>(() => h.Execute(Bars(0, 1), []));
var rng = new Random(469);
var rows = Enumerable.Range(0, 301).Select(i => Enumerable.Range(0, rng.Next(45))
    .Select(j => (tick: rng.Next(-30, 30), units: rng.Next(1, 300), sign: rng.Next(-1, 2))).ToArray()).ToArray();
var tape = rows.Select(row => row.Select(x =>
    Fill(x.tick / 10.0, x.units, x.sign == 1 ? buy : x.sign == -1 ? sell : unknown)).ToArray()).ToArray();
var stream = Bars(.1, 10, tape);
foreach (double width in new[] { .1, 1, 1.5, 3, 5, 10, 21, 100 })
{
    h.Execute(stream, [width, 7]);
    var cached = Clasterizator.Read(ctx, stream, width)!;
    double steps = Math.Max(1, width);
    var delta = new ClasterBuySellDelta { Context = ctx };
    delta.Execute(stream, [width]);
    var volumes = ClasterBuySellDelta.Read(ctx, stream, width, false)!;
    for (int i = 0; i < rows.Length; i++)
    {
        var groups = Enumerable.Range(0, rows[i].Length).GroupBy(j => Math.Floor(rows[i][j].tick / steps)).ToArray();
        Check(groups.Length == cached[i].Count && groups.Length == volumes[i].Count, "Row count");
        foreach (var group in groups)
        {
            decimal lower = (decimal)group.Key * (decimal)steps / 10;
            var trades = cached[i][lower];
            Check(trades.Count == group.Count(), "Trade count");
            decimal lots = 0;
            int k = 0;
            foreach (int j in group)
            {
                Check(ReferenceEquals(trades[k++], tape[i][j]), "Trade and order");
                lots += rows[i][j].sign * rows[i][j].units / 10m;
            }
            Check(lots == volumes[i][lower], "Cluster volume delta");
        }
    }
}

Console.WriteLine($"Clasterizator.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
