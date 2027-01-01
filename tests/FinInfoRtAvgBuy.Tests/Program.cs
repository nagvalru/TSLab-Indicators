using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtAvgBuy();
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
Check("missing count", 3, new FinInfo { BuySqty = 21 }, 0);
Check("missing quantity", 3, new FinInfo { BuyCount = 6 }, 0);
Check("zero orders", 3, new FinInfo { BuyCount = 0, BuySqty = 21 }, 0);
Check("zero quantity", 3, new FinInfo { BuyCount = 6, BuySqty = 0 }, 0);
var first = new FinInfo { BuyCount = 6, BuySqty = 21, SellCount = 9, SellSqty = 18 };
Check("one bar", 1, first, 3.5);
var before = Check("original snapshot", 3, first, 3.5);
var second = new FinInfo { BuyCount = 8, BuySqty = 50 };
Check("same bars, new snapshot", 3, second, 6.25);
Check("longer series", 4, second, 6.25);
Check("same snapshot", 4, second, 6.25);
Check("lost connection", 4, null, 0);
Check("fraction", 4, new FinInfo { BuyCount = 3, BuySqty = 1 }, 1.0 / 3);
Check("no rounding", 10000, new FinInfo { BuyCount = 8, BuySqty = 1.25 }, 0.15625);
if (before.Any(value => value != 3.5))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtAvgBuy: {cases} cases, {bars} bars OK");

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
