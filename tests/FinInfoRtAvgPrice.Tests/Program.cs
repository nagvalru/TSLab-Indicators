using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtAvgPrice();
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
Check("last trade only", 3, new FinInfo { LastPrice = 119 }, 0);
Check("zero", 3, new FinInfo { AvgPrice = 0, LastPrice = 100 }, 0);
var first = new FinInfo { AvgPrice = 101.25, LastPrice = 105, Bid = 104, Ask = 106 };
Check("one bar", 1, first, 101.25);
var before = Check("original snapshot", 3, first, 101.25);
var second = new FinInfo { AvgPrice = 102.75, LastPrice = 105 };
Check("same bars, new snapshot", 3, second, 102.75);
Check("same snapshot", 3, second, 102.75);
Check("longer series", 4, new FinInfo { AvgPrice = 102.75, LastPrice = 100 }, 102.75);
Check("lost connection", 4, null, 0);
Check("price without last trade", 4, new FinInfo { AvgPrice = 100.1 }, 100.1);
Check("negative price", 4, new FinInfo { AvgPrice = -10.125 }, -10.125);
double exact = Math.BitIncrement(101.25);
Check("no rounding", 10000, new FinInfo { AvgPrice = exact }, exact);
Check("original instrument", 3, first, 101.25);
if (before.Any(value => value != 101.25))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtAvgPrice: {cases} cases, {bars} bars OK");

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
