using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtMinDeal();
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
Check("other prices only", 3, new FinInfo { PriceMin = 80, MaxDeal = 110, LastPrice = 108 }, 0);
Check("reported zero", 3, new FinInfo { MinDeal = 0, PriceMin = -100, LastPrice = 10 }, 0);
var first = new FinInfo { MinDeal = 97.75, PriceMin = 85, MaxDeal = 105, LastPrice = 99 };
Check("one bar", 1, first, 97.75);
var before = Check("original snapshot", 3, first, 97.75);
var second = new FinInfo { MinDeal = 95.5, PriceMin = 85, MaxDeal = 105, LastPrice = 99 };
Check("same bars, new snapshot", 3, second, 95.5);
Check("same snapshot", 3, second, 95.5);
Check("longer series", 4, second, 95.5);
Check("lost connection", 4, null, 0);
Check("different price limit, high and last trade", 4, new FinInfo { MinDeal = 95.5, PriceMin = 80, MaxDeal = 107, LastPrice = 101 }, 95.5);
Check("fractional low", 4, new FinInfo { MinDeal = 0.1 }, 0.1);
Check("negative price", 4, new FinInfo { MinDeal = -10.125 }, -10.125);
Check("higher minimum after a change of snapshot", 3, new FinInfo { MinDeal = 99.75 }, 99.75);
Check("missing after a reported minimum", 3, new FinInfo { PriceMin = 120 }, 0);
double exact = Math.BitIncrement(95.5);
Check("no rounding", 10000, new FinInfo { MinDeal = exact }, exact);
Check("original instrument", 3, first, 97.75);
if (before.Any(value => value != 97.75))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtMinDeal: {cases} cases, {bars} bars OK");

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
