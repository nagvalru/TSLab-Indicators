using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new EntryBarNumFromSrc();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) || typeof(EntryBarNumFromSrc).GetProperties().Length != 0)
    throw new Exception("Expected a single-instrument numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(int entry, int exit) => Mock<IPosition>((m, _) => m.Name switch
{
    "get_EntryBarNum" => entry,
    "get_ExitBarNum" => exit,
    _ => throw new Exception($"Unexpected position lookup: {m.Name}")
});

var first = Position(3, 5);
var second = Position(1, 8);
IPosition?[] bars = [null, null, null, null, null, first, first, first, second, second, second];
int[] expected = [0, 0, 0, 0, 0, 3, 3, 3, 1, 1, 1];
var requested = new List<int>();
var positions = Mock<IPositionsList>((m, args) =>
{
    if (m.Name != "GetLastPositionClosed" || args is not [int bar])
        throw new Exception($"Unexpected list lookup: {m.Name}");
    requested.Add(bar);
    return bars[bar];
});
var security = Mock<ISecurity>((m, _) =>
    m.Name == "get_Positions" ? positions : throw new Exception($"Unexpected security lookup: {m.Name}"));
if (block.Execute(null!, 0) != 0 || block.Execute(security, -1) != 0 ||
    block.Execute(Mock<ISecurity>((_, _) => null), 0) != 0 || requested.Count != 0)
    throw new Exception("Missing context or negative bar.");

void Check(int bar, int entry)
{
    int before = requested.Count;
    double actual = block.Execute(security, bar);
    if (actual != entry || requested.Count != before + 1 || requested[^1] != bar)
        throw new Exception($"Bar {bar}: expected {entry}, received {actual}.");
}

foreach (int bar in Enumerable.Range(0, bars.Length)) Check(bar, expected[bar]);
for (int bar = bars.Length - 1; bar >= 0; bar--) Check(bar, expected[bar]);
// A tie belongs to TSLab. Changing its selection must change the entry index immediately.
bars[10] = Position(2, 10);
Check(10, 2);
bars[10] = Position(7, 10);
Check(10, 7);
bars[10] = Position(0, 10);
Check(10, 0);
bars[10] = null;
Check(10, 0);
bars[10] = Position(4, 11);
Check(10, 0);

// Cover every possible entry, exit and subsequent query in a 32-bar history.
bars = new IPosition?[32];
for (int entry = 0; entry < bars.Length; entry++)
    for (int exit = entry; exit < bars.Length; exit++)
    {
        var closed = Position(entry, exit);
        for (int bar = exit; bar < bars.Length; bar++)
        {
            bars[bar] = closed;
            Check(bar, entry);
        }
    }
Console.WriteLine($"Entry Bar of Last Closed Position: {requested.Count} historical queries and 3 context checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
