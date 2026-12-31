using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new AllPositionsCount();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) || typeof(AllPositionsCount).GetProperties().Length != 0)
    throw new Exception("Expected a single-instrument numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(bool isLong) => Mock<IPosition>((m, _) =>
    m.Name == "get_IsLong" ? isLong : throw new Exception($"Unexpected position lookup: {m.Name}"));

var first = Position(true);
var second = Position(true);
var shortSide = Position(false);
// Entry at bar 2, full exit at 4 and no open positions on bars 4 and 5.
// A second position opens at 6, changes size at 7 and closes at 9.
// Both completed positions must still count after the third entry at 10.
IPosition[][] bars = [
    [], [], [first], [first], [first], [first], [first, shortSide],
    [first, shortSide], [first, shortSide], [first, shortSide],
    [first, shortSide, second], [first, shortSide, second]
];
int[] expected = [0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3];
var requested = new List<int>();
int walks = 0;
IEnumerable<IPosition> OnBar(int bar)
{
    walks++;
    foreach (var item in bars[bar]) yield return item;
}

var positions = Mock<IPositionsList>((m, args) =>
{
    if (m.Name != "GetClosedOrActiveForBar" || args?[0] is not int bar)
        throw new Exception($"Unexpected list lookup: {m.Name}");
    requested.Add(bar);
    return OnBar(bar);
});
var security = Mock<ISecurity>((m, _) =>
    m.Name == "get_Positions" ? positions : throw new Exception($"Unexpected security lookup: {m.Name}"));
if (block.Execute(null!, 0) != 0 || block.Execute(security, -1) != 0 ||
    block.Execute(Mock<ISecurity>((_, _) => null), 0) != 0 || requested.Count != 0)
    throw new Exception("Missing context or negative bar.");

void Check(int bar, int count)
{
    int before = requested.Count;
    double actual = block.Execute(security, bar);
    if (actual != count || requested.Count != before + 1 || requested[^1] != bar || walks != requested.Count)
        throw new Exception($"Bar {bar}: expected {count}, received {actual}. Check query and iteration count.");
}

foreach (int bar in Enumerable.Range(0, bars.Length)) Check(bar, expected[bar]);
for (int bar = bars.Length - 1; bar >= 0; bar--) Check(bar, expected[bar]);
// Recalculate the same bar after a new fill, then recalculate without it.
bars[^1] = [first, shortSide, second, Position(false)];
Check(bars.Length - 1, 4);
bars[^1] = [first, shortSide, second];
Check(bars.Length - 1, 3);
Check(5, 1);
Check(0, 0);

// Exercise every direction combination for lists up to eight positions.
for (int size = 0; size <= 8; size++)
{
    for (int mask = 0; mask < (1 << size); mask++)
    {
        bars[0] = Enumerable.Range(0, size).Select(i => Position((mask & (1 << i)) != 0)).ToArray();
        Check(0, size);
    }
}
Console.WriteLine($"Total Position Count: {walks} single-pass queries and 3 context checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
