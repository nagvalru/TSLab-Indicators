using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtSumQty();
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
    Array.Fill(copy, double.NaN);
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
    if (index != size || !double.IsNaN(copy[0]) || !double.IsNaN(copy[^1]))
        throw new Exception($"{label}: copy or enumeration failed");
    ++cases;
    bars += size;
    return result;
}

Check("empty", 0, null, 0);
Check("empty with snapshot", 0, new FinInfo { SumQty = 320 }, 0);
Check("no snapshot", 3, null, 0);
Check("no fields", 3, new FinInfo(), 0);
Check("no quantity", 3, new FinInfo { NoDeal = 15, SumVolume = 12954, LastPrice = 95 }, 0);
Check("reported zero", 3, new FinInfo { SumQty = 0, NoDeal = 15, SumVolume = 12954 }, 0);
var snapshot = new FinInfo { SumQty = 320, NoDeal = 15, SumVolume = 12954 };
Check("single bar", 1, snapshot, 320);
var before = Check("original snapshot", 3, snapshot, 320);
snapshot.SumQty = 359;
Check("same bars, updated snapshot", 3, snapshot, 359);
Check("same snapshot", 3, snapshot, 359);
Check("longer series", 4, snapshot, 359);
Check("changed count and turnover", 4, new FinInfo { SumQty = 359, NoDeal = 17, SumVolume = 13500, LastPrice = 119 }, 359);
Check("fraction", 4, new FinInfo { SumQty = 0.125, NoDeal = 1, SumVolume = 7 }, 0.125);
Check("integer beyond float precision", 4, new FinInfo { SumQty = 16777217, NoDeal = 19, SumVolume = 100000000 }, 16777217);
Check("lower reported value", 4, new FinInfo { SumQty = 4, NoDeal = 2, SumVolume = 1050 }, 4);
Check("lost snapshot", 4, null, 0);
Check("zero count", 3, new FinInfo { SumQty = 0.5, NoDeal = 0, SumVolume = 0 }, 0.5);
Check("smallest positive double", 3, new FinInfo { SumQty = double.Epsilon }, double.Epsilon);
Check("signed input as supplied", 3, new FinInfo { SumQty = -0.5 }, -0.5);
double exact = Math.BitIncrement(359.0);
Check("no rounding", 10000, new FinInfo { SumQty = exact }, exact);
Check("restored", 3, snapshot, 359);
if (before.Any(value => value != 320))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtSumQty: {cases} cases, {bars} bars OK");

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
