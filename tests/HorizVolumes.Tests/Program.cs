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
var start = new DateTime(2026, 12, 1, 10, 0, 0);
var h = new HorizVolumes();
Check(h.ClasterWidth == 5 && h.LotCount == 5000 && h.ResetPeriod == 6 && !h.UseDayNotBars, "Defaults");
Throws<ArgumentNullException>(() => h.Execute(null!));
Match(h.Execute(Source(1, 1, [], [])));
h.LotCount = 100;
DateTime[] dates = [start, start.AddMinutes(1), start.AddMinutes(2), start.AddMinutes(3), start.AddMinutes(4)];
ITrade[][] trades = [[Fill(102, 60)], [Fill(104, 40)], [Fill(111, 200)], [Fill(103, 1)], []];
var source = Source(1, 1, dates, trades);
Match(h.Execute(source), 0, 100, 110, 100, 100);
Match(h.Execute(Source(1, 1, [start, start.AddMinutes(1)],
    [[Fill(111, 200), Fill(102, 100)], [Fill(103, 10), Fill(112, 1)]])), 100, 110);
Match(h.Execute(Source(1, 10, dates[..2], [[Fill(102, 500)], [Fill(104, 500)]])), 0, 100);
Match(h.Execute(Source(1, 1, dates[..2], [[], []])), 0, 0);
Match(h.Execute(Source(1, 1, dates[1..3], [[Fill(105, 100)], [Fill(118, 100)]])), 0, 0);
Match(h.Execute(Source(1, 1, [start.AddMinutes(-1), start], [[Fill(110, 100)], [Fill(115, 100)]])), 0, 115);
Match(h.Execute(Source(1, 1, [start, start.AddDays(1)], [[Fill(103, 50)], [Fill(103, 50)]])), 0, 100);
Match(h.Execute(Source(1, 1, [start], [[Fill(double.NaN, 100), Fill(103, -1), Fill(103, double.NaN)]])), 0);
Match(h.Execute(Source(1, 1, [start], [[Fill(-1, 100)]])), -5);
Throws<ArgumentException>(() => h.Execute(Source(0, 1, dates, trades)));
Throws<ArgumentException>(() => h.Execute(Source(1, 0, dates, trades)));
foreach (int k in new[] { 0, 11 }) Throws<ArgumentOutOfRangeException>(() => new HorizVolumes { ClasterWidth = k }.Execute(source));
foreach (int k in new[] { 99, 100001 }) Throws<ArgumentOutOfRangeException>(() => new HorizVolumes { LotCount = k }.Execute(source));
foreach (int k in new[] { 0, 101 }) Throws<ArgumentOutOfRangeException>(() => new HorizVolumes { ResetPeriod = k }.Execute(source));

// Neither a date change nor a gap restarts a bar-based period.
var crossed = Source(1, 1, [start, start.AddMinutes(1), start.AddDays(2), start.AddDays(3)],
    [[Fill(102, 100)], [Fill(103, 1)], [Fill(104, 1)], [Fill(115, 101)]]);
h.ResetPeriod = 2;
Match(h.Execute(crossed), 100, 100, 0, 115);
h.UseDayNotBars = true;
Match(h.Execute(crossed), 100, 100, 100, 115);
h.ResetPeriod = 1;
Match(h.Execute(crossed), 100, 100, 0, 115);
Match(h.Execute(Source(1, 1, [start.Date, start.Date.AddDays(2)], [[Fill(112, 110)], []], true)), 110, 0);
h.UseDayNotBars = false;
h.ResetPeriod = 100;
h.ClasterWidth = 3;
Match(h.Execute(Source(0.1, 1, dates[..3], [[Fill(0.3, 100)], [Fill(0.6, 100)], [Fill(0.9, 100)]])), 0.3, 0.6, 0.9);
for (int width = 1; width <= 10; width++)
{
    h.ClasterWidth = width;
    foreach (decimal tick in new[] { 0.00001m, 0.1m, 0.05m, 0.25m, 1m, 10m })
    foreach (int n in new[] { 1, 2, 3, 11, 999, 300001 })
    {
        double edge = (double)(n * width * tick);
        double prev = (double)((n - 1) * width * tick);
        foreach (var (price, expected) in new[] { (Math.BitDecrement(edge), prev), (edge, edge), (Math.BitIncrement(edge), edge) })
            Match(h.Execute(Source((double)tick, 1, [start], [[Fill(price, 100)]])), expected);
    }
}
foreach (var value in new[] { Math.BitDecrement(100d), 100d, Math.BitIncrement(100d) })
    Match(h.Execute(Source(1, 1, [start], [[Fill(101, value)]])), value < 100 ? 0 : 100);
Match(h.Execute(Source(1, 1, [start], [Enumerable.Repeat(Fill(102, 0.1), 1000).ToArray()])), 100);
var thresholdSource = Source(1, 1, dates[..3], [[Fill(102, 99)], [Fill(101, 49901)], [Fill(105, 50000)]]);
for (int threshold = 100; threshold <= 100000; threshold += 100)
{
    h.LotCount = threshold;
    Match(h.Execute(thresholdSource), 0, threshold <= 50000 ? 100 : 0, 100);
}

h.LotCount = 100;
h.ClasterWidth = 5;
var rng = new Random(353);
var bars = Enumerable.Range(0, 303).Select(i => start.AddDays(i / 9 * 2).AddMinutes(i % 9)).ToArray();
var tape = bars.Select(_ => Enumerable.Range(0, rng.Next(8))
    .Select(_ => (price: rng.Next(101, 132), qty: rng.Next(1, 72))).ToArray()).ToArray();
var random = Source(1, 1, bars, tape.Select(row => row.Select(x => Fill(x.price, x.qty)).ToArray()).ToArray());
foreach (bool days in new[] { false, true })
for (int period = 1; period <= 100; period++)
{
    h.UseDayNotBars = days;
    h.ResetPeriod = period;
    int window = period * (days ? 9 : 1);
    var actual = h.Execute(random);
    for (int i = 0; i < bars.Length; i++)
    {
        int[] counts = new int[27];
        int last = 0;
        for (int j = i / window * window; j <= i; j++)
        foreach (var fill in tape[j])
        {
            int group = fill.price / 5;
            if ((counts[group] += fill.qty) >= 100) last = group * 5;
        }
        Check(actual[i] == last, $"Mismatch for period {period}, day mode {days}, bar {i}");
    }
}
Console.WriteLine($"HorizVolumes.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
