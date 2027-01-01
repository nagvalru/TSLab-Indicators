using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtChange();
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
Check("prices and percent only", 3, new FinInfo { LastPrice = 119, PrevPrice = 100, ChangePercent = 19 }, 0);
Check("reported zero", 3, new FinInfo { Change = 0, LastPrice = 100, ChangePercent = 3 }, 0);
var first = new FinInfo { Change = 3.25, LastPrice = 203.25, PrevPrice = 200, ChangePercent = 1.625 };
Check("one bar", 1, first, 3.25);
var before = Check("original snapshot", 3, first, 3.25);
var second = new FinInfo { Change = -1.5, LastPrice = 198.5, PrevPrice = 200, ChangePercent = -0.75 };
Check("same bars, new snapshot", 3, second, -1.5);
Check("same snapshot", 3, second, -1.5);
Check("longer series", 4, second, -1.5);
Check("lost connection", 4, null, 0);
Check("independent value", 4, new FinInfo { Change = 1.875, LastPrice = 90, PrevPrice = 80, ChangePercent = 12.5 }, 1.875);
Check("change alone", 4, new FinInfo { Change = -0.1 }, -0.1);
Check("positive sign near zero", 3, new FinInfo { Change = double.Epsilon }, double.Epsilon);
Check("negative sign near zero", 3, new FinInfo { Change = -double.Epsilon }, -double.Epsilon);
double exact = Math.BitDecrement(-1.5);
Check("no rounding", 10000, new FinInfo { Change = exact }, exact);
Check("original instrument", 3, first, 3.25);
if (before.Any(value => value != 3.25))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtChange: {cases} cases, {bars} bars OK");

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
