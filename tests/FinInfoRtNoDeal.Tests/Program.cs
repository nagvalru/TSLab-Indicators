using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtNoDeal();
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
Check("volume and last price only", 3, new FinInfo { SumQty = 110, LastPrice = 99 }, 0);
Check("reported zero", 3, new FinInfo { NoDeal = 0, SumQty = 115, LastPrice = 0 }, 0);
var first = new FinInfo { NoDeal = 128, SumQty = 505, LastPrice = 99 };
Check("one bar", 1, first, 128);
var before = Check("original snapshot", 3, first, 128);
var second = new FinInfo { NoDeal = 131, SumQty = 505, LastPrice = 99 };
Check("same bars, new snapshot", 3, second, 131);
Check("same snapshot", 3, second, 131);
Check("longer series", 4, second, 131);
Check("no snapshot after a valid reading", 4, null, 0);
Check("different volume and last price", 4, new FinInfo { NoDeal = 131, SumQty = 725, LastPrice = 101 }, 131);
Check("fraction passed through", 4, new FinInfo { NoDeal = 0.1 }, 0.1);
Check("negative input passed through", 4, new FinInfo { NoDeal = -10.125 }, -10.125);
Check("new trading day", 4, new FinInfo { NoDeal = 1, SumQty = 2 }, 1);
Check("missing after a reported count", 3, new FinInfo { SumQty = 725 }, 0);
Check("above float integer precision", 3, new FinInfo { NoDeal = 16777217 }, 16777217);
Check("above int range", 3, new FinInfo { NoDeal = 2147483648d }, 2147483648d);
double exact = Math.BitIncrement(131);
Check("no rounding", 10000, new FinInfo { NoDeal = exact }, exact);
Check("original instrument", 3, first, 128);
if (before.Any(value => value != 128))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtNoDeal: {cases} cases, {bars} bars OK");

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
