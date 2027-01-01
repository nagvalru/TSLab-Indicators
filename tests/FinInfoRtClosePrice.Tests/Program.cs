using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtClosePrice();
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
Check("other prices only", 3, new FinInfo { LastPrice = 119, PrevPrice = 100, AvgPrice = 108 }, 0);
Check("reported zero", 3, new FinInfo { ClosePrice = 0, LastPrice = 100, PrevPrice = 105 }, 0);
var first = new FinInfo { ClosePrice = 102.25, LastPrice = 105, PrevPrice = 100, AvgPrice = 103.125 };
Check("one bar", 1, first, 102.25);
var before = Check("original snapshot", 3, first, 102.25);
var second = new FinInfo { ClosePrice = 104.5, LastPrice = 105, PrevPrice = 100, AvgPrice = 103.125 };
Check("same bars, new snapshot", 3, second, 104.5);
Check("same snapshot", 3, second, 104.5);
Check("longer series", 4, second, 104.5);
Check("lost connection", 4, null, 0);
Check("different last and previous trades", 4, new FinInfo { ClosePrice = 104.5, LastPrice = 90, PrevPrice = 80, AvgPrice = 85 }, 104.5);
Check("no last trade", 4, new FinInfo { ClosePrice = 0.1 }, 0.1);
Check("negative price", 4, new FinInfo { ClosePrice = -10.125 }, -10.125);
double exact = Math.BitIncrement(104.5);
Check("no rounding", 10000, new FinInfo { ClosePrice = exact }, exact);
Check("original instrument", 3, first, 102.25);
if (before.Any(value => value != 102.25))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtClosePrice: {cases} cases, {bars} bars OK");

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
