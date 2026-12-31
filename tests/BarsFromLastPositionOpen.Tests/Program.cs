using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new BarsFromLastPositionOpen();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) || typeof(BarsFromLastPositionOpen).GetProperties().Length != 0)
    throw new Exception("Expected a single-instrument numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(int entry) => Mock<IPosition>((m, _) =>
    m.Name == "get_EntryBarNum" ? entry : throw new Exception($"Unexpected position lookup: {m.Name}"));

var older = Position(2);
var newer = Position(5);
IPosition?[] bars = [
    null, null, older, older, older, newer, newer, newer, newer, newer, newer
];
int[] expected = [0, 0, 0, 1, 2, 0, 1, 2, 3, 4, 5];
var requested = new List<int>();
var positions = Mock<IPositionsList>((m, args) =>
{
    if (m.Name != "GetLastPosition" || args is not [int bar])
        throw new Exception($"Unexpected list lookup: {m.Name}");
    requested.Add(bar);
    return bars[bar];
});
var security = Mock<ISecurity>((m, _) =>
    m.Name == "get_Positions" ? positions : throw new Exception($"Unexpected security lookup: {m.Name}"));
if (block.Execute(null!, 0) != 0 || block.Execute(security, -1) != 0 ||
    block.Execute(Mock<ISecurity>((_, _) => null), 0) != 0 || requested.Count != 0)
    throw new Exception("Missing context or negative bar.");

void Check(int bar, int age)
{
    int before = requested.Count;
    double actual = block.Execute(security, bar);
    if (actual != age || requested.Count != before + 1 || requested[^1] != bar)
        throw new Exception($"Bar {bar}: expected {age}, received {actual}.");
}

foreach (int bar in Enumerable.Range(0, bars.Length)) Check(bar, expected[bar]);
for (int bar = bars.Length - 1; bar >= 0; bar--) Check(bar, expected[bar]);
// Recalculate with a new entry, then restore an earlier entry and finally remove both.
bars[10] = Position(10);
Check(10, 0);
bars[10] = older;
Check(10, 8);
bars[10] = null;
Check(10, 0);
bars[10] = Position(11);
Check(10, 0);

// Enter on bars 2 and 7. The newer position closes on 13, the older on 27.
// Neither exit may alter the entry bar, including on a replay in reverse.
bars = new IPosition?[35];
older = Position(2);
newer = Position(7);
for (int bar = 0; bar < bars.Length; bar++)
    bars[bar] = bar < 2 ? null : bar < 7 ? older : newer;
foreach (int bar in new[] { 6, 7, 13, 26, 27, 28, 34, 27, 6, 34 })
    Check(bar, bar < 7 ? 4 : bar - 7);

// Independently count the intervening bars for every entry and query in a 32-bar history.
bars = new IPosition?[32];
for (int entry = 0; entry < bars.Length; entry++)
{
    int elapsed = 0;
    for (int bar = entry; bar < bars.Length; bar++)
    {
        bars[bar] = Position(entry);
        Check(bar, elapsed++);
    }
}
Console.WriteLine($"Bars Since Last Entry: {requested.Count} historical queries and 3 context checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
