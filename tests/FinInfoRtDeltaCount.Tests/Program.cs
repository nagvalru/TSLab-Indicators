using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtDeltaCount();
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
Check("quantities only", 4, new FinInfo { BuySqty = 900, SellSqty = 120 }, 0);
Check("buy count only", 3, new FinInfo { BuyCount = 11 }, 11);
Check("sell count only", 3, new FinInfo { SellCount = 8 }, -8);
Check("two zero counts", 3, new FinInfo { BuyCount = 0, SellCount = 0 }, 0);
Check("same count, different volumes", 3, new FinInfo { BuyCount = 9, SellCount = 9, BuySqty = 300, SellSqty = 100 }, 0);
var first = new FinInfo { BuyCount = 12, SellCount = 7, BuySqty = 120, SellSqty = 350 };
Check("one bar", 1, first, 5);
var before = Check("original snapshot", 3, first, 5);
var second = new FinInfo { BuyCount = 6, SellCount = 10, BuySqty = 120, SellSqty = 350 };
Check("same bars, new snapshot", 3, second, -4);
Check("same snapshot", 3, second, -4);
Check("longer series", 4, second, -4);
Check("lost connection", 4, null, 0);
Check("different volumes", 4, new FinInfo { BuyCount = 6, SellCount = 10, BuySqty = 900, SellSqty = 120 }, -4);
Check("precision", 4, new FinInfo { BuyCount = 2.625, SellCount = 1.5 }, 1.125);
Check("one step above", 3, new FinInfo { BuyCount = Math.BitIncrement(9), SellCount = 9 }, Math.ScaleB(1, -49));
Check("one step below", 3, new FinInfo { BuyCount = Math.BitDecrement(9), SellCount = 9 }, -Math.ScaleB(1, -49));
Check("large counts", 10000, new FinInfo { BuyCount = 3000000001, SellCount = 3000000000 }, 1);
Check("original instrument", 3, first, 5);
if (before.Any(value => value != 5))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtDeltaCount: {cases} cases, {bars} bars OK");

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
