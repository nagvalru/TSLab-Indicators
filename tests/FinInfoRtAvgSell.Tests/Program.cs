using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtAvgSell();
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
Check("missing count", 3, new FinInfo { SellSqty = 21 }, 0);
Check("missing quantity", 3, new FinInfo { SellCount = 6 }, 0);
Check("zero orders", 3, new FinInfo { SellCount = 0, SellSqty = 21 }, 0);
Check("zero quantity", 3, new FinInfo { SellCount = 6, SellSqty = 0 }, 0);
var first = new FinInfo { SellCount = 5, SellSqty = 32, BuyCount = 2, BuySqty = 100 };
Check("one bar", 1, first, 6.4);
var before = Check("original snapshot", 3, first, 6.4);
var second = new FinInfo { SellCount = 4, SellSqty = 35, BuyCount = 2, BuySqty = 100 };
Check("same bars, new snapshot", 3, second, 8.75);
Check("longer series", 4, second, 8.75);
Check("same snapshot", 4, second, 8.75);
Check("opposite side only", 3, new FinInfo { BuyCount = 2, BuySqty = 100 }, 0);
Check("different buy orders", 3, new FinInfo { SellCount = 4, SellSqty = 35, BuyCount = 12, BuySqty = 80 }, 8.75);
Check("lost connection", 4, null, 0);
Check("fraction", 4, new FinInfo { SellCount = 3, SellSqty = 1 }, 1.0 / 3);
Check("no rounding", 10000, new FinInfo { SellCount = 8, SellSqty = 1.25 }, 0.15625);
if (before.Any(value => value != 6.4))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtAvgSell: {cases} cases, {bars} bars OK");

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
