using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new ActiveShortsCount();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) || typeof(ActiveShortsCount).GetProperties().Length != 0)
    throw new Exception("Expected a single-instrument numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(bool isShort) => Mock<IPosition>((m, _) =>
    m.Name == "get_IsShort" ? isShort : throw new Exception($"Unexpected position lookup: {m.Name}"));

var first = Position(true);
var second = Position(true);
var longSide = Position(false);
// Independent snapshots model fills, a size change, partial exit, and a final close.
IPosition[][] bars = [
    [], [longSide], [first, longSide], [first], [first], [first, second],
    [first, second], [second], [], [second, longSide], [longSide], []
];
int[] expected = [0, 0, 1, 1, 1, 2, 2, 1, 0, 1, 0, 0];
var requested = new List<int>();
int walks = 0;
IEnumerable<IPosition> OnBar(int bar)
{
    walks++;
    foreach (var item in bars[bar]) yield return item;
}

var positions = Mock<IPositionsList>((m, args) =>
{
    if (m.Name != "GetActiveForBar" || args?[0] is not int bar)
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
bars[^1] = [first];
Check(bars.Length - 1, 1);
bars[^1] = [first, second, longSide];
Check(bars.Length - 1, 2);
bars[^1] = [];
Check(bars.Length - 1, 0);
Check(5, 2);

// Exercise every direction combination for lists up to eight positions.
for (int size = 0; size <= 8; size++)
{
    for (int mask = 0; mask < (1 << size); mask++)
    {
        bars[0] = Enumerable.Range(0, size).Select(i => Position((mask & (1 << i)) != 0)).ToArray();
        Check(0, System.Numerics.BitOperations.PopCount((uint)mask));
    }
}
Console.WriteLine($"Active Short Position Count: {walks} single-pass queries and 3 context checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
