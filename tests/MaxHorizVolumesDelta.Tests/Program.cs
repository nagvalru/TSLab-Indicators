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
void Match(IList<double> actual, params double[] expected)
{
    Check(actual.Count == expected.Length, "Series length");
    for (int i = 0; i < actual.Count; i++)
        Check(actual[i].Equals(expected[i]), $"Bar {i}: expected {expected[i]}, got {actual[i]}");
}
static T Stub<T>(Func<MethodInfo, object?> read) where T : class
{
    var stub = DispatchProxy.Create<T, MarketData>();
    ((MarketData)(object)stub).Read = (m, _) => read(m);
    return stub;
}
static ITrade Fill(double price, double quantity, TradeDirection side = TradeDirection.Buy) => Stub<ITrade>(m => m.Name switch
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


var start = new DateTime(2026, 12, 22, 10, 0, 0);
var h = new MaxHorizVolumesDelta();
Check(h.ResetPeriod == 1 && h.ClasterWidth == 1 && !h.UseTradesCount, "Defaults");
Throws<ArgumentNullException>(() => h.Execute(null!));

// volume
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602), start.Date.AddMinutes(603), start.Date.AddMinutes(2040)],
    [[Fill(102, 6), Fill(104, 4, TradeDirection.Sell), Fill(107, 9, TradeDirection.Sell)], [Fill(107, 1, TradeDirection.Sell)], [Fill(107, 1, TradeDirection.Sell)], [], [Fill(113, 2)]], false)), 2, 2, -11, -11, 2);

// count
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = true;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602), start.Date.AddMinutes(603), start.Date.AddMinutes(2040)],
    [[Fill(102, 6), Fill(104, 4, TradeDirection.Sell), Fill(107, 9, TradeDirection.Sell)], [Fill(107, 1, TradeDirection.Sell)], [Fill(107, 1, TradeDirection.Sell)], [], [Fill(113, 2)]], false)), 0, 0, -3, -3, 1);

// countSelectsByVolume
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = true;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600)],
    [[Fill(107, 1), Fill(108, 1), Fill(109, 1), Fill(103, 6, TradeDirection.Sell)]], false)), -1);

// twoDays
h.ResetPeriod = 2;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600), start.Date.AddMinutes(2040), start.Date.AddMinutes(3480)],
    [[Fill(101, 2)], [Fill(106, 1, TradeDirection.Sell)], [Fill(111, 1)]], false)), 2, 2, 1);

// prehistory
h.ResetPeriod = 2;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(0), start.Date.AddMinutes(2040), start.Date.AddMinutes(3480), start.Date.AddMinutes(4920)],
    [[Fill(130, 9)], [Fill(101, 2)], [Fill(106, 1, TradeDirection.Sell)], [Fill(111, 1)]], false)), 0, 2, 2, 1);

// reverseTie
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602)],
    [[Fill(113, 10, TradeDirection.Sell), Fill(107, 10)], [], [Fill(107, 1)]], false)), -10, -10, 11);

// noTen
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(601), start.Date.AddMinutes(2041)],
    [[Fill(103, 10)], [Fill(107, 10)]], false)), 0, 0);

// daily
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(0), start.Date.AddMinutes(1440), start.Date.AddMinutes(2880)],
    [[Fill(103, 7)], [Fill(107, 2, TradeDirection.Sell)], [Fill(111, 20)]], true)), 7, -2, 20);

// tickPointOne
h.ResetPeriod = 1;
h.ClasterWidth = 1;
h.UseTradesCount = false;
Match(h.Execute(Source(0.1, 1, [start.Date.AddMinutes(600)],
    [[Fill(0.2, 3, TradeDirection.Sell), Fill(0.3, 4)]], false)), 4);

// negative
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600)],
    [[Fill(-7, 3)]], false)), 3);

// positiveInZeroBucket
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600)],
    [[Fill(2, 3)]], false)), 3);

// unknownQty
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600)],
    [[Fill(102, 2), Fill(103, 4, TradeDirection.Unknown)]], false)), 2);

// unknownCount
h.ResetPeriod = 1;
h.ClasterWidth = 5;
h.UseTradesCount = true;
Match(h.Execute(Source(1, 1, [start.Date.AddMinutes(600)],
    [[Fill(102, 2), Fill(103, 4, TradeDirection.Unknown)]], false)), 1);

// empty
h.ResetPeriod = 1;
h.ClasterWidth = 1;
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [],
    [], false)));

var sell = TradeDirection.Sell;
var unknown = TradeDirection.Unknown;
var instrument = Source(1, 10, [start, start.AddMinutes(1), start.AddMinutes(2)],
    [[Fill(101, 45), Fill(101, 25, sell), Fill(102, 60, sell)],
     [Fill(102, 11, unknown)], [Fill(101, 1, unknown)]]);
Match(h.Execute(instrument), 2, -6, -6);
h.UseTradesCount = true;
Match(h.Execute(instrument), 0, -1, -1);
h.UseTradesCount = false;
Match(h.Execute(Source(1, 1, [start, start.AddMinutes(1), start.AddMinutes(2)],
    [[Fill(101, 4)], [Fill(101, 4, sell)], [Fill(101, 2, sell)]])), 4, 0, -2);
Match(h.Execute(Source(1, 1, [start], [[Fill(double.NaN, 1), Fill(9, 0), Fill(10, -1),
    Fill(12, double.NaN), Fill(1, 5, unknown), Fill(4, 4)]])), 0);
Match(h.Execute(Source(0.1, 1, [start], [[Fill(0.3, 0.1), Fill(0.3, 0.2), Fill(0.4, 0.3, sell)]])), 0.3);
foreach (double x in new[] { -0.3, 0.0, 0.3, 47500.2 })
{
    Match(h.Execute(Source(0.1, 1, [start], [[Fill(Math.BitDecrement(x), 2, sell),
        Fill(x, 3), Fill(Math.BitIncrement(x), 1)]])), 4);
}
foreach (int p in new[] { 0, 101 })
{
    h.ResetPeriod = p;
    Throws<ArgumentOutOfRangeException>(() => h.Execute(instrument));
}
h.ResetPeriod = 1;
foreach (int c in new[] { 0, 11 })
{
    h.ClasterWidth = c;
    Throws<ArgumentOutOfRangeException>(() => h.Execute(instrument));
}
h.ClasterWidth = 1;
Throws<ArgumentException>(() => h.Execute(Source(0, 1, [start], [[]])));
Throws<ArgumentException>(() => h.Execute(Source(1, 0, [start], [[]])));

// Reconstruct the profile independently for each prefix. Resolve equal totals
// by the index of the last trade, then calculate both signed measures.
var rng = new Random(473);
var dates = Enumerable.Range(0, 204).Select(i => start.AddDays(i / 2 * 2).AddMinutes(i % 2)).ToArray();
var sides = new[] { TradeDirection.Buy, sell, unknown };
var tape = dates.Select(_ => Enumerable.Range(0, rng.Next(6)).Select(j =>
    (price: rng.Next(-14, 25), qty: rng.Next(1, 8), side: rng.Next(3))).ToArray()).ToArray();
var sample = Source(1, 10, dates, tape.Select(row => row.Select(x =>
    Fill(x.price, x.qty, sides[x.side])).ToArray()).ToArray());
for (int width = 1; width <= 10; width++)
for (int period = 1; period <= 100; period++)
{
    h.ResetPeriod = period;
    h.ClasterWidth = width;
    h.UseTradesCount = false;
    var volume = h.Execute(sample);
    h.UseTradesCount = true;
    var count = h.Execute(sample);
    Check(volume.Count == dates.Length && count.Count == dates.Length, "Series lengths");
    for (int i = 0; i < dates.Length; i++)
    {
        var rows = new Dictionary<int, (int total, int last, int signed, int orders)>();
        int order = 0;
        for (int b = i / (2 * period) * 2 * period; b <= i; b++)
            foreach (var x in tape[b])
            {
                int k = (int)Math.Floor((double)x.price / width);
                var value = rows.GetValueOrDefault(k);
                int sign = x.side == 0 ? 1 : x.side == 1 ? -1 : 0;
                rows[k] = (value.total + x.qty, order++, value.signed + sign * x.qty, value.orders + sign);
            }
        var winner = rows.Values.OrderByDescending(x => x.total).ThenBy(x => x.last).FirstOrDefault();
        Check(volume[i] == winner.signed / 10.0, $"Volume at {i}, width {width}, period {period}");
        Check(count[i] == winner.orders, $"Count at {i}, width {width}, period {period}");
    }
}
Console.WriteLine($"MaxHorizVolumesDelta.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
