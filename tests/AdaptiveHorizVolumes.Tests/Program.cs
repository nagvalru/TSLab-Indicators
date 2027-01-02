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
        Check(actual[i] == expected[i], $"Bar {i}: expected {expected[i]}, got {actual[i]}");
}
static T Stub<T>(Func<MethodInfo, object?> read) where T : class
{
    var stub = DispatchProxy.Create<T, MarketData>();
    ((MarketData)(object)stub).Read = (m, _) => read(m);
    return stub;
}
static ITrade Fill(double price, double quantity, TradeNumber id = default) => Stub<ITrade>(m => m.Name switch
{
    "get_Price" => price,
    "get_TradeNo" => id,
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

var start = new DateTime(2026, 12, 1, 10, 0, 0);
var h = new AdaptiveHorizVolumes();
Check(h.ResetPeriod == 6 && !h.UseDayNotBars, "Defaults");
Throws<ArgumentNullException>(() => h.Execute(null!, [], []));
Match(h.Execute(Source(1, 1, [], []), [], []));

// threshold
h.ResetPeriod = 6;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602), start.Date.AddMinutes(603), start.Date.AddMinutes(604), start.Date.AddMinutes(605)],
    [[Fill(100, 10, 11L), Fill(102, 10, 12L)], [], [Fill(102, 2, 13L)], [], [], []]),
    [4, 8, 8, 8, 8, 8], [10, 10, 10, 11, 30, 8]), 102, 100, 102, 102, 0, 100);

// tradeNumber
h.ResetPeriod = 6;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602)],
    [[Fill(100, 4, 120L), Fill(102, 8, 90L)], [Fill(102, 1, 125L), Fill(100, 1, 115L)], [Fill(104, 1, 130L)]]),
    [4, 8, 8], [4, 4, 4]), 100, 102, 100);

// midnightBars
h.ResetPeriod = 2;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041), start.Date.AddMinutes(2042)],
    [[Fill(100, 4, 1L)], [Fill(100, 1, 2L)], [], []]),
    [4, 8, 8, 8], [5, 5, 5, 5]), 0, 100, 0, 0);

// midnightDays
h.ResetPeriod = 1;
h.UseDayNotBars = true;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041), start.Date.AddMinutes(2042)],
    [[Fill(100, 4, 1L)], [Fill(100, 1, 2L)], [], []]),
    [4, 8, 8, 8], [5, 5, 5, 5]), 0, 0, 0, 0);

// missingOpen
h.ResetPeriod = 6;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(601), start.Date.AddMinutes(602)],
    [[Fill(100, 2, 1L)], [Fill(102, 2, 2L)]]),
    [4, 8], [1, 1]), 0, 0);

// daily
h.ResetPeriod = 6;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(1440)],
    [[Fill(100, 2, 1L)], [Fill(102, 2, 2L)]], true),
    [4, 8], [1, 1]), 100, 102);

// thresholdChange
h.ResetPeriod = 6;
h.UseDayNotBars = false;
Match(h.Execute(Source(0.5, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(602)],
    [[Fill(100, 10, 1L)], [], []]),
    [4, 8, 8], [11, 10, 12]), 0, 100, 0);

var dates = Enumerable.Range(0, 8).Select(i => start.AddMinutes(i)).ToArray();
h.UseDayNotBars = false;
h.ResetPeriod = 8;
var book = Source(1, 10, dates,
    [[Fill(105, 50, 20L), Fill(102, 50, 20L)], [Fill(106, 20, "90")],
     [Fill(101, 1, 40L), Fill(105, 5, 60L), Fill(105, 5, 10L)],
     [Fill(106, 10, 70L)], [], [], [], []]);
Match(h.Execute(book, [5], [5, 5, 5, double.NaN, 9, Math.BitIncrement(9d), 8, 0]),
    100, 100, 100, 0, 105, 0, 105, 100);
Match(h.Execute(book, [5], [5, 6, 8, 9, 9, 9, 9, 9]), 100, 105, 105, 105, 105, 105, 105, 105);
Match(h.Execute(book, [], [5, 5, 5, 6, 6, 6, 5, 0]), 102, 102, 105, 105, 105, 105, 102, 101);
Match(h.Execute(Source(0.1, 1, dates[..3],
    [[Fill(0.3, 0.1)], [Fill(0.4, 0.2)], []]), [3], [0.3, 0.3, Math.BitIncrement(0.3)]), 0, 0.3, 0);
h.ResetPeriod = 1;
Match(h.Execute(Source(0.1, 1, dates[..4], [[Fill(Math.BitDecrement(0.3), 1)],
    [Fill(0.3, 1)], [Fill(Math.BitIncrement(0.3), 1)], [Fill(-0.1, 1)]]), [], [1, 1, 1, 1]), 0.2, 0.3, 0.3, -0.1);
Match(h.Execute(Source(1, 1, dates[..2], [[Fill(106, 1, "10"), Fill(112, 2, "20")], []]),
    [5], [1, 0]), 105, 0);
foreach (double width in new[] { -1, 0, 1.5, double.NaN, double.PositiveInfinity })
    Throws<ArgumentOutOfRangeException>(() => h.Execute(book, [width], new double[8]));
Throws<ArgumentException>(() => h.Execute(book, [1], [1]));
foreach (int p in new[] { 0, 101 })
{
    h.ResetPeriod = p;
    Throws<ArgumentOutOfRangeException>(() => h.Execute(book, [1], new double[8]));
}

// Compare against a fresh grouping of individual trades over each period.
var rng = new Random(125);
var timeline = Enumerable.Range(0, 320).Select(i => start.AddDays(i / 4).AddMinutes(i % 4)).ToArray();
var tape = timeline.Select(_ => Enumerable.Range(0, rng.Next(8))
    .Select(j => (price: rng.Next(100, 140), qty: rng.Next(1, 11), id: (long)rng.Next(0, 12))).ToArray()).ToArray();
var instrument = Source(1, 1, timeline, tape.Select(items => items.Select(x => Fill(x.price, x.qty, x.id)).ToArray()).ToArray());
var gates = timeline.Select(_ => (double)rng.Next(1, 80)).ToArray();
foreach (bool days in new[] { false, true })
foreach (int period in new[] { 1, 2, 6, 17, 100 })
{
    h.UseDayNotBars = days;
    h.ResetPeriod = period;
    int length = period * (days ? 4 : 1);
    var actual = h.Execute(instrument, [5], gates);
    for (int i = 0; i < timeline.Length; i++)
    {
        int begin = i / length * length;
        int expected = tape[begin..(i + 1)].SelectMany(row => row).GroupBy(x => x.price / 5)
            .Where(group => group.Sum(x => x.qty) >= gates[i])
            .OrderByDescending(group => tape[i].LastOrDefault(x => x.price / 5 == group.Key).id)
            .ThenBy(group => group.Key).Select(group => group.Key * 5).FirstOrDefault();
        Check(expected == actual[i], $"Bar {i}, period {period}, days {days}");
    }
}
Console.WriteLine($"AdaptiveHorizVolumes.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
