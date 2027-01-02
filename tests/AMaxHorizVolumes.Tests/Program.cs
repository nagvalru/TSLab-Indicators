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


var start = new DateTime(2026, 12, 22, 10, 0, 0);
var h = new AMaxHorizVolumes();
Check(h.ResetPeriod == 1, "Default reset period");
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Match(h.Execute(Source(1, 1, [], []), []));

// firstDay
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(601), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041)],
    [[Fill(102, 10)], [Fill(104, 1)], [Fill(107, 8)], [Fill(110, 9)]]),
    [5, 4, 5, 4]), 100, 100, 105, 110);

// secondSession
h.ResetPeriod = 2;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(600), start.Date.AddMinutes(2040), start.Date.AddMinutes(3480), start.Date.AddMinutes(3481)],
    [[Fill(102, 10)], [Fill(107, 9)], [Fill(107, 8)], [Fill(110, 9)]]),
    [5, 4, 5, 4]), 100, 100, 105, 110);

// prehistory
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041), start.Date.AddMinutes(2042)],
    [[], [Fill(107, 10)], [Fill(113, 10)], [Fill(114, 1)]]),
    [2, 5, 4, 7]), 0, 105, 105, 110);

// reverseTie
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041)],
    [[], [Fill(113, 10), Fill(107, 10)], []]),
    [2, 5, 4]), 0, 110, 110);

// noTen
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(601), start.Date.AddMinutes(2041)],
    [[Fill(103, 10)], [Fill(107, 10)]]),
    [5, 5]), 0, 0);

// daily
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(1440), start.Date.AddMinutes(2880)],
    [[Fill(103, 7)], [Fill(107, 2)], [Fill(111, 20)]], true),
    [5, 4, 0]), 100, 104, 111);

// fraction
h.ResetPeriod = 1;
Match(h.Execute(Source(1, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(2040), start.Date.AddMinutes(2041)],
    [[], [Fill(107, 10)], [Fill(110, 11)]]),
    [5, 1.5, 2]), 0, 106.5, 109.5);

// tickPointOne
h.ResetPeriod = 1;
Match(h.Execute(Source(0.1, 1,
    [start.Date.AddMinutes(0), start.Date.AddMinutes(2040)],
    [[], [Fill(0.3, 1)]]),
    [1, 1]), 0, 0.3);

var bars = new[] { start, start.AddMinutes(1), start.AddDays(3), start.AddDays(4), start.AddDays(4).AddMinutes(1) };
ITrade[][] trades = [[Fill(102, 11)], [Fill(106, 11)], [Fill(109, 2)], [], [Fill(104, 3)]];
var source = Source(1, 10, bars, trades);
h.ResetPeriod = 2;
Match(h.Execute(source, [5, 1, 4, 3, 10]), 100, 100, 105, 0, 102);
Match(h.Execute(source, [5, double.NaN, 4, double.NaN, 1]), 100, 100, 105, double.NaN, double.NaN);
Match(h.Execute(source, [double.PositiveInfinity, 4, 4, 3, 10]), double.NaN, double.NaN, double.NaN, 0, 102);
h.ResetPeriod = 1;
Match(h.Execute(source, [-5, 1, 4, 0, 10]), 102, 102, 108, 0, 104);
Match(h.Execute(Source(0.1, 1, [start, start.AddDays(1), start.AddDays(2), start.AddDays(3)],
    [[Fill(Math.BitDecrement(0.3), 1)], [Fill(0.3, 1)], [Fill(Math.BitIncrement(0.3), 1)], [Fill(-0.1, 1)]]),
    [1, 1, 1, 3]), 0.2, 0.3, 0.3, -0.3);
foreach (var q in new[] { Math.BitDecrement(0.3), 0.3, Math.BitIncrement(0.3) })
    Match(h.Execute(Source(1, 1, [start], [[Fill(108, 0.1), Fill(108, 0.2), Fill(101, q)]]),
        [1]), q > 0.3 ? 101 : 108);
Match(h.Execute(Source(1, 1, [start], [[Fill(110, 0), Fill(102, 4), Fill(110, double.NaN)]]), [1]), 102);
Match(h.Execute(Source(1, 1, [start], [[Fill(110, 2), Fill(102, 5), Fill(110, 3)]]), [1]), 102);
Throws<ArgumentNullException>(() => h.Execute(source, null!));
Throws<ArgumentException>(() => h.Execute(source, []));
Throws<ArgumentException>(() => h.Execute(Source(0, 1, bars, trades), new double[5]));
foreach (int p in new[] { 0, 101 })
{
    h.ResetPeriod = p;
    Throws<ArgumentOutOfRangeException>(() => h.Execute(source, new double[5]));
}

// Rebuild every prefix from individual trades. Rank by total and then by
// the position of the final trade that produced that total.
var rng = new Random(466);
var timeline = Enumerable.Range(0, 306).Select(i => start.AddDays(i / 3).AddMinutes(i % 3)).ToArray();
var tape = timeline.Select(_ => Enumerable.Range(0, rng.Next(8))
    .Select(j => (price: rng.Next(100, 145), qty: rng.Next(1, 9))).ToArray()).ToArray();
var instrument = Source(1, 10, timeline, tape.Select(items => items.Select(x => Fill(x.price, x.qty)).ToArray()).ToArray());
var widths = timeline.Select(_ => rng.Next(1, 13) / 2d).ToArray();
for (int p = 1; p <= 100; p++)
{
    h.ResetPeriod = p;
    var actual = h.Execute(instrument, widths);
    for (int i = 0; i < timeline.Length; i++)
    {
        int begin = i / (p * 3) * p * 3;
        double width = Math.Max(1, widths[begin]);
        var profile = new Dictionary<double, (int total, int last)>();
        int order = 0;
        for (int b = begin; b <= i; b++)
            foreach (var x in tape[b])
            {
                double price = Math.Floor(x.price / width) * width;
                profile[price] = (profile.GetValueOrDefault(price).total + x.qty, order++);
            }
        var expected = profile.OrderByDescending(x => x.Value.total).ThenBy(x => x.Value.last)
            .Select(x => x.Key).FirstOrDefault();
        Check(expected == actual[i], $"Bar {i}, period {p}");
    }
}
// MaxHorizVolumes with a fixed cluster width is the constant-input case.
// The date before the first 10:00 bar must not shorten the first period.
h.ResetPeriod = 2;
Match(h.Execute(Source(1, 1, [start.AddDays(-1), start, start.AddDays(1), start.AddDays(2)],
    [[Fill(130, 9)], [Fill(101, 2)], [Fill(106, 1)], [Fill(111, 1)]]), [5, 5, 5, 5]), 130, 130, 105, 105);
Match(h.Execute(Source(1, 1, [start.AddDays(-1).Date, start, start.AddDays(1), start.AddDays(2)],
    [[Fill(130, 9)], [Fill(101, 2)], [Fill(106, 1)], [Fill(111, 1)]]), [5, 5, 5, 5]), 0, 100, 100, 110);
Match(h.Execute(Source(1, 1, [start], [[Fill(-2, 1)]]), [5]), -5);
Match(h.Execute(Source(1, 1, [start], [[Fill(104, 3), Fill(105, 3)]]), [5]), 100);
Match(h.Execute(Source(1, 1, [start], [[Fill(105, 3), Fill(104, 3)]]), [5]), 105);

// Dividing 47500.2 by 0.1 in binary can yield 475001.99999999994.
// Moving that trade to the preceding bucket would change the peak.
Match(h.Execute(Source(0.1, 1, [start],
    [[Fill(47438.4, 13.168), Fill(47499.9, 12.976), Fill(47500.2, 2.947)]]), [3]), 47438.4);

// All 10 widths and all 100 periods. Rebuild the profile from scratch for each bar.
// At equal totals the group whose last trade occurred first reached the peak first.
for (int width = 1; width <= 10; width++)
{
    var constant = Enumerable.Repeat((double)width, timeline.Length).ToArray();
    for (int period = 1; period <= 100; period++)
    {
        h.ResetPeriod = period;
        var actual = h.Execute(instrument, constant);
        Check(actual.Count == timeline.Length, "Fixed width series length");
        for (int i = 0; i < timeline.Length; i++)
        {
            int begin = i / (period * 3) * period * 3;
            var profile = new Dictionary<int, (int total, int last)>();
            int order = 0;
            for (int b = begin; b <= i; b++)
                foreach (var x in tape[b])
                {
                    int lower = x.price / width * width;
                    profile[lower] = (profile.GetValueOrDefault(lower).total + x.qty, order++);
                }
            int expected = profile.OrderByDescending(x => x.Value.total).ThenBy(x => x.Value.last)
                .Select(x => x.Key).FirstOrDefault();
            Check(expected == actual[i], $"Bar {i}, width {width}, period {period}");
        }
    }
}
Console.WriteLine($"AMaxHorizVolumes.Tests {checks} checks passed.");

public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
