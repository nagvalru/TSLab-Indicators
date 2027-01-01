using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtPrice2PrevAvg();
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

Check("empty", 0, null, 0);
Check("no snapshot", 3, null, 0);
Check("no fields", 3, new FinInfo(), 0);
Check("other prices only", 3, new FinInfo { ClosePrice = 119, PrevPrice = 100, LastPrice = 108 }, 0);
Check("reported zero", 3, new FinInfo { Price2PrevAvg = 0, ClosePrice = 100, LastPrice = 105 }, 0);
var first = new FinInfo { Price2PrevAvg = -1.25, ClosePrice = 115, PrevPrice = 95, LastPrice = 99 };
Check("one bar", 1, first, -1.25);
var before = Check("original snapshot", 3, first, -1.25);
var second = new FinInfo { Price2PrevAvg = 0.875, ClosePrice = 115, PrevPrice = 95, LastPrice = 99 };
Check("same bars, new snapshot", 3, second, 0.875);
Check("same snapshot", 3, second, 0.875);
Check("longer series", 4, second, 0.875);
Check("lost connection", 4, null, 0);
Check("different close, previous price and last trade", 4, new FinInfo { Price2PrevAvg = 0.875, ClosePrice = 120, PrevPrice = 80, LastPrice = 85 }, 0.875);
Check("fractional field value", 4, new FinInfo { Price2PrevAvg = 0.1 }, 0.1);
Check("negative price", 4, new FinInfo { Price2PrevAvg = -10.125 }, -10.125);
Check("lower value after a change of snapshot", 3, new FinInfo { Price2PrevAvg = 0.25 }, 0.25);
Check("missing after a reported value", 3, new FinInfo { ClosePrice = 120 }, 0);
Check("zero price denominators", 4, new FinInfo { Price2PrevAvg = 0.25, PrevPrice = 0, ClosePrice = 0, LastPrice = 99 }, 0.25);
Check("percentage supplied separately", 3, new FinInfo { Price2PrevAvg = -1.25, ChangePercent = 7.5, LastPrice = 99 }, -1.25);
Check("no replacement by percentage", 3, new FinInfo { ChangePercent = 7.5, PrevPrice = 95, LastPrice = 99 }, 0);
double exact = Math.BitIncrement(0.875);
Check("no rounding", 10000, new FinInfo { Price2PrevAvg = exact }, exact);
Check("original instrument", 3, first, -1.25);
if (before.Any(value => value != -1.25))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtPrice2PrevAvg: {cases} cases, {bars} bars OK");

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
