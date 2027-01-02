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
static ITrade Fill(double price, double quantity) => Stub<ITrade>(m => m.Name switch
{
    "get_Price" => price,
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


var h = new AvgClasterVolume();
Check(h.InitAvgVolume == 0 && h.InitClasterCnt == 0, "Default seed");
Throws<ArgumentNullException>(() => h.Execute(null!, [], []));
var empty = Source(1, 1, [], []);
Match(h.Execute(empty, [], []));
Throws<ArgumentNullException>(() => h.Execute(empty, null!, []));
Throws<ArgumentNullException>(() => h.Execute(empty, [], null!));
var start = new DateTime(2026, 12, 22, 8, 15, 0);
ISecurity Bars(double tick, double lot, params ITrade[][] rows) =>
    Source(tick, lot, Enumerable.Range(0, rows.Length).Select(i => start.AddDays(i)).ToArray(), rows);
var example = Bars(1, 1,
    [Fill(1, 9), Fill(5, 6), Fill(6, 4), Fill(10, 20)],
    [Fill(5, 30)], [], [Fill(5, 9)]);
Match(h.Execute(example, [5, 9, 9, 9], [10, 40, 40, 40]), 15, 20, 20, 20);
Match(h.Execute(Bars(1, 1, [Fill(1, 6)], [Fill(1, 6)], [Fill(1, 10)], [Fill(1, 20)]),
    [1], [10]), 0, 0, 10, 15);
Match(h.Execute(Bars(1, 1, [Fill(0, .5), Fill(1, 1), Fill(2, 3)], [], [Fill(1, 5)]),
    [], []), 2, 2, 3);
h.InitAvgVolume = 500;
h.InitClasterCnt = 100;
Match(h.Execute(Bars(1, 1, [], [Fill(1, 5)], []), [], []), 5, 5, 5);
h.InitAvgVolume = 100;
h.InitClasterCnt = 0;
Match(h.Execute(Bars(1, 1, [], [Fill(1, 2)]), [], []), 0, 102);
h.InitAvgVolume = h.InitClasterCnt = 100000;
Match(h.Execute(Bars(.01, 10, [], [Fill(1, 10)]), [1], [1]), 1, 1);
h.InitAvgVolume = h.InitClasterCnt = 0;

var limits = Bars(.1, 1, [Fill(1, Math.BitDecrement(1.5))], [Fill(1, 1.5)],
    [Fill(1, Math.BitIncrement(1.5))], [Fill(1, 3)]);
Match(h.Execute(limits, [1.5], [1.5]), 0, 1.5, 1.5, 2);
var fractional = Bars(.1, 10, [Fill(.2, 1), Fill(.3, 1), Fill(.3, 2), Fill(.4, 1)]);
Match(h.Execute(fractional, [1], [.3]), .3);
Match(h.Execute(fractional, [.3], [Math.BitIncrement(.3)]), 0);
Match(h.Execute(fractional, [1.5], [.3]), .4);
Match(h.Execute(Bars(.1, 1, [Fill(.3, .1), Fill(.3, .2)]), [1], [.3]), .3);
foreach (double sign in new[] { -1d, 1d })
{
    double boundary = sign * .3;
    var prices = Bars(.1, 1, [Fill(Math.BitDecrement(boundary), 5),
        Fill(boundary, 2), Fill(Math.BitIncrement(boundary), 4)]);
    Match(h.Execute(prices, [3], [6]), 6);
}
Match(h.Execute(Bars(1, 1, [Fill(1, 0), Fill(2, -1), Fill(1, double.NaN),
    Fill(double.PositiveInfinity, 2), Fill(-1, 8), Fill(0, 2)]), [3], [0]), 5);
foreach (var bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    Match(h.Execute(fractional, [bad], [1]), double.NaN);
    Match(h.Execute(fractional, [1], [bad]), double.NaN);
}
Throws<ArgumentException>(() => h.Execute(Bars(0, 1, [Fill(1, 1)]), [], []));
Throws<ArgumentException>(() => h.Execute(Bars(1, 0, [Fill(1, 1)]), [], []));
foreach (var bad in new[] { -1, 100001 })
{
    Throws<ArgumentOutOfRangeException>(() => new AvgClasterVolume { InitClasterCnt = bad }.Execute(example, [], []));
    Throws<ArgumentOutOfRangeException>(() => new AvgClasterVolume { InitAvgVolume = bad }.Execute(example, [], []));
}
Throws<ArgumentOutOfRangeException>(() => new AvgClasterVolume { InitAvgVolume = double.NaN }.Execute(example, [], []));

// Independently group integer tick indices by bar, then count qualifying groups.
var rng = new Random(467);
var data = Enumerable.Range(0, 257).Select(i => Enumerable.Range(0, rng.Next(32))
    .Select(j => (tick: rng.Next(-20, 21), qty: rng.Next(1, 121))).ToArray()).ToArray();
var trades = data.Select(row => row.Select(x => Fill(x.tick / 10.0, x.qty)).ToArray()).ToArray();
var series = Bars(.1, 10, trades);
foreach (double width in new[] { .25, 1, 1.5, 3, 5, 10, 21, 100 })
foreach (double gate in new[] { 0, .1, 1, 2.5, 10, 10000 })
foreach (var (seed, number) in new[] { (0, 0), (100, 0), (500, 100), (100000, 100000) })
{
    h.InitAvgVolume = seed;
    h.InitClasterCnt = number;
    var y = h.Execute(series, [width], [gate]);
    int count = number, units = seed * 10;
    for (int i = 0; i < data.Length; ++i)
    {
        foreach (var group in data[i].GroupBy(x => Math.Floor(x.tick / Math.Max(1, width))))
        {
            int volume = group.Sum(x => x.qty);
            if (volume < gate * 10) continue;
            count++;
            units += volume;
        }
        double expected = count > 0 ? (double)units / (10 * count) : 0;
        Check(Math.Abs(expected - y[i]) <= 2 * (Math.BitIncrement(expected) - expected),
            $"Bar {i}, width {width}, minimum {gate}, initial sum {seed}, count {number}: {y[i]} vs {expected}");
    }
}
Console.WriteLine($"AvgClasterVolume.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
