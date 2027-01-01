using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtLastUpdate();
int cases = 0, bars = 0;

IList<double> Check(string label, int size, FinInfo? data, double expected)
{
    state.Bars = new IDataBar[size];
    state.Snapshot = data;
    state.Reads = 0;
    var result = block.Execute(source);
    if (result.Count != size || state.Reads != (size == 0 ? 0 : 1))
        throw new Exception($"{label}: incorrect number of values or snapshot reads");

    var copy = new double[size + 2];
    result.CopyTo(copy, 1);
    var array = result.ToArray();
    int index = 0;
    foreach (var value in result)
    {
        if (value != expected || result[index] != expected ||
            array[index] != expected || copy[index + 1] != expected)
            throw new Exception($"{label}, bar {index}: expected {expected:R}, got {value:R}");
        ++index;
    }
    if (index != size || copy[0] != 0 || copy[^1] != 0)
        throw new Exception($"{label}: copy or enumeration failed");
    ++cases;
    bars += size;
    return result;
}

DateTime t1 = new(2026, 12, 22, 10, 0, 0, 125);
DateTime t2 = t1.AddMilliseconds(4500);
const double start = 63_933_530_400_125;
FinInfo At(DateTime t) => new() { LastTradeUpdate = t >= t1 ? t1.AddSeconds(-1) : null, LastUpdate = t, LastPrice = 102.25 };
Check("empty", 0, null, 0);
Check("no snapshot", 3, null, 0);
Check("blank snapshot", 3, new FinInfo(), 0);
Check("update only", 3, new FinInfo { LastUpdate = t1 }, start);
Check("trade only", 3, new FinInfo { LastTradeUpdate = t1 }, 0);
Check("quote update", 3, new FinInfo { LastUpdate = t1, Bid = 101, Ask = 103, BuySqty = 5, SellSqty = 7 }, start);
Check("same quotes later", 3, new FinInfo { LastUpdate = t2, Bid = 101, Ask = 103, BuySqty = 5, SellSqty = 7 }, start + 4500);
Check("year one", 3, At(DateTime.MinValue), 0);
Check("first tick", 1, At(DateTime.MinValue.AddTicks(1)), 0.0001);
Check("Unix epoch", 1, At(DateTime.UnixEpoch), 62_135_596_800_000);
Check("last tick", 3, At(DateTime.MaxValue), 315_537_897_600_000);
Check("one bar", 1, At(t1), start);
var before = Check("snapshot", 3, At(t1), start);
Check("changed snapshot", 3, At(t2), start + 4500);
Check("longer series", 4, At(t2), start + 4500);
Check("different trade time and price", 4, new FinInfo { LastTradeUpdate = t2.AddSeconds(-1), LastUpdate = t2, LastPrice = 105.5 }, start + 4500);
Check("fraction", 3, At(t1.AddTicks(1250)), start + 0.125);
Check("lower adjacent tick", 3, At(t1.AddTicks(39)), start);
Check("upper adjacent tick", 3, At(t1.AddTicks(40)), Math.BitIncrement(start));
Check("below boundary", 3, At(t1.AddTicks(-40)), Math.BitDecrement(start));
Check("no time zone conversion", 3, At(DateTime.SpecifyKind(t1, DateTimeKind.Local)), start);
Check("UTC", 3, At(DateTime.SpecifyKind(t1, DateTimeKind.Utc)), start);
Check("lost connection", 4, null, 0);
Check("original instrument", 10000, At(t1), start);

// Use the correctly rounded decimal string as an independent reference.
foreach (long origin in new long[] { 0, (1L << 53) - 5000, t1.Ticks, DateTime.MaxValue.Ticks - 9999 })
{
    for (long tick = origin; tick < origin + 10000; tick++)
    {
        var exact = (tick / 10000m).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var expected = double.Parse(exact, System.Globalization.CultureInfo.InvariantCulture);
        Check("timestamp " + tick, 1, At(new DateTime(tick)), expected);
    }
}
if (before.Any(value => value != start))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtLastUpdate: {cases} cases, {bars} bars OK");

public class SecurityStub : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    public FinInfo? Snapshot { get; set; }
    public int Reads { get; set; }

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_Bars" => Bars,
        "get_FinInfo" when ++Reads == 1 => Snapshot,
        _ => throw new NotSupportedException(method?.Name)
    };
}
