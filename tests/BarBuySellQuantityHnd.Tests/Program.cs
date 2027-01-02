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
    string symbol = "RIH7", double tick = .1, double lot = 10)
{
    var bars = dates.Select((date, i) => Stub<IDataBar>(m => m.Name switch
    {
        "get_Date" => dates[i], _ => throw new NotSupportedException(m.Name)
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
var block = new BarBuySellQuantityHnd { Context = ctx };
var start = new DateTime(2026, 12, 22, 10, 0, 0);
Check(block.Direction == TradeDirection.Unknown, "Default mode");
Check(block.Execute(Source(1, [])).Count == 0, "Empty input");
var times = Enumerable.Range(0, 6).Select(i => start.AddMinutes(i)).ToArray();
ITrade[][] trades = [
    [Fill(10, 30, TradeDirection.Buy), Fill(11, 6, TradeDirection.Sell)],
    [Fill(12, 20, TradeDirection.Buy), Fill(10, 5, TradeDirection.Unknown)],
    [],
    [Fill(10, 7, TradeDirection.Sell)],
    [Fill(10, 4, TradeDirection.Buy), Fill(10, 9, TradeDirection.Buy)],
    [Fill(12, 2, TradeDirection.Unknown)]];
var source = Source(1, times, trades);
Throws<InvalidOperationException>(() => block.Execute(source));
Throws<ArgumentNullException>(() => block.Execute(null!));
feeder.Execute(source);
Check(block.Execute(source).SequenceEqual(new double[] { 0, .5, 0, 0, 0, .2 }), "Unknown only");
block.Direction = TradeDirection.Buy;
Check(block.Execute(source).SequenceEqual(new double[] { 3, 2, 0, 0, 1.3, 0 }), "Buy");
block.Direction = TradeDirection.Sell;
Check(block.Execute(source).SequenceEqual(new double[] { .6, 0, 0, .7, 0, 0 }), "Sell");
block.Direction = (TradeDirection)99;
Throws<ArgumentOutOfRangeException>(() => block.Execute(source));
block.Direction = TradeDirection.Buy;
Throws<InvalidOperationException>(() => block.Execute(Source(1, times, trades)));
times[0] = start.AddMinutes(-1);
Throws<InvalidOperationException>(() => block.Execute(source));
times[0] = start;
var original = block.Execute(source).ToArray();
trades[0][0] = Fill(10, 40, TradeDirection.Buy);
feeder.Execute(source);
Check(block.Execute(source).SequenceEqual(new double[] { 4, 2, 0, 0, 1.3, 0 }), "Corrected tape");
trades[0][0] = Fill(10, 30, TradeDirection.Buy);
feeder.Execute(source);
Check(block.Execute(source).SequenceEqual(original), "Restored tape");
var rng = new Random(489);
var sides = new[] { TradeDirection.Buy, TradeDirection.Sell, TradeDirection.Unknown };
var dates = Enumerable.Range(0, 400).Select(i => start.AddMinutes(i + 3 * (i / 11) + 1100 * (i / 200))).ToArray();
var tape = dates.Select(_ => Enumerable.Range(0, rng.Next(0, 11))
    .Select(j => Fill(rng.Next(-8, 8), rng.Next(1, 2000) / 1000d, sides[rng.Next(3)])).ToArray()).ToArray();
foreach (var lot in new[] { 1, 10, 100 })
foreach (var side in sides)
{
    block.Direction = side;
    double[] Run(int first, int end)
    {
        var input = Source(1, dates[first..end], tape[first..end], lot: lot);
        feeder.Execute(input);
        return block.Execute(input).ToArray();
    }
    var full = Run(0, dates.Length);
    for (int i = 0; i < full.Length; ++i)
    {
        // Independent of the cached price levels, including repeated prices.
        var expected = (double)(tape[i].Where(tr => tr.Direction == side)
            .Sum(tr => (decimal)tr.Quantity) / lot);
        Check(full[i] == expected, $"Mismatch {lot}, {side}, {i}");
    }
    foreach (int n in new[] { 1, 2, 3, 7, 45, 202, 399 })
    {
        Check(full[..n].SequenceEqual(Run(0, n)), "Growing prefix");
        Check(full[n..].SequenceEqual(Run(n, dates.Length)), "Later start");
    }
}
Console.WriteLine($"BarBuySellQuantityHnd.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
