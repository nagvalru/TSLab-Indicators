using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, SecurityStub>();
var state = (SecurityStub)(object)source;
var block = new FinInfoRtReaderIsTradingEnabled();
int cases = 0, bars = 0;

IList<bool> Check(string label, int size, FinInfo? data, bool expected)
{
    state.Bars = new IDataBar[size];
    state.Snapshot = data;
    state.Reads = 0;
    var result = block.Execute(source);
    if (result.Count != size || state.Reads != (size == 0 ? 0 : 1))
        throw new Exception($"{label}: incorrect number of values or snapshot reads");

    // The original constant series supported indexing but threw on CopyTo.
    // Use the opposite flag as a sentinel so unwritten false values also fail.
    var copy = new bool[size + 2];
    Array.Fill(copy, !expected);
    result.CopyTo(copy, 1);
    var array = result.ToArray();
    int index = 0;
    foreach (var value in result)
    {
        if (value != expected || result[index] != expected ||
            array[index] != expected || copy[index + 1] != expected)
            throw new Exception($"{label}, bar {index}: expected {expected}, got {value}");
        ++index;
    }
    if (index != size || copy[0] == expected || copy[^1] == expected)
        throw new Exception($"{label}: copy or enumeration failed");
    ++cases;
    bars += size;
    return result;
}

Check("empty", 0, null, false);
Check("empty with snapshot", 0, new FinInfo { IsTradingEnabled = true }, true);
Check("no snapshot", 3, null, false);
Check("default flag", 3, new FinInfo(), false);
Check("only price", 3, new FinInfo { LastPrice = 95 }, false);
Check("single false", 1, new FinInfo { IsTradingEnabled = false }, false);
Check("single true", 1, new FinInfo { IsTradingEnabled = true }, true);
var snapshot = new FinInfo { IsTradingEnabled = true, LastPrice = 95 };
// Recalculation reads one status for the entire history. Mutate the same
// snapshot and check that previously returned arrays remain independent.
var before = Check("enabled", 3, snapshot, true);
snapshot.IsTradingEnabled = false;
var after = Check("same bars, disabled", 3, snapshot, false);
Check("same snapshot", 3, snapshot, false);
Check("added bar", 4, snapshot, false);
snapshot.LastPrice = 119;
Check("changed price", 4, snapshot, false);
snapshot.IsTradingEnabled = true;
Check("enabled again", 4, snapshot, true);
Check("missing after true", 4, null, false);
Check("replacement snapshot", 4, new FinInfo { IsTradingEnabled = false }, false);
Check("long series, enabled", 10000, snapshot, true);
Check("long series, disabled", 10000, new FinInfo { IsTradingEnabled = false }, false);
Check("restored", 3, snapshot, true);
if (before.Any(value => !value) || after.Any(value => value))
    throw new Exception("A subsequent calculation changed a previously returned series");
Console.WriteLine($"FinInfoRtReaderIsTradingEnabled: {cases} cases, {bars} bars OK");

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
