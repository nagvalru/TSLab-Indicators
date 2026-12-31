using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new LotsInLastTrade();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) ||
    typeof(LotsInLastTrade).GetProperties().Length != 0)
    throw new Exception("Expected a security input, numeric output and no parameters.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

int count = 0;
int currentBar = -1;
int calls = 0;
IPosition? latest = null;
var positions = Mock<IPositionsList>((method, args) =>
{
    if (method.Name != "GetLastPositionClosed" || (int)args![0]! != currentBar)
        throw new Exception(method.Name);
    calls++;
    return latest;
});
var security = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? positions : throw new Exception(method.Name));

IPosition Position(int exit, double lots) => Mock<IPosition>((method, _) => method.Name switch
{
    "get_ExitBarNum" => (object)exit,
    "get_Shares" when exit >= 0 && exit <= currentBar => lots,
    _ => throw new Exception(method.Name)
});

void Check(int i, IPosition? selected, double expected)
{
    currentBar = i;
    calls = 0;
    latest = selected;
    double actual = block.Execute(security, i);
    if (!actual.Equals(expected) || calls != (i < 0 ? 0 : 1))
        throw new Exception($"Bar {i}, expected {expected}, got {actual}, calls {calls}.");
    count++;
}

if (block.Execute(null!, 1) != 0)
    throw new Exception("Missing input.");
Check(-1, null, 0);
Check(0, null, 0);
Check(0, Position(0, 3.5), 3.5);
Check(4, Position(-1, 2), 0);
Check(4, Position(5, 2), 0);
Check(4, Position(4, 17), 17);
Check(4, Position(4, -3), 3);
Check(4, null, 0);
foreach (double value in new[] { -double.Epsilon, -0.0, 0.0, double.Epsilon, 0.125, -2.75, double.MaxValue, 1.0, -1.0 })
    Check(8, Position(7, value), Math.Abs(value));

var random = new Random(320);
for (int sample = 0; sample < 1000; sample++)
{
    var trades = Enumerable.Range(0, random.Next(0, 15)).Select(_ =>
    {
        int entry = random.Next(0, 7);
        return new Trade(entry, random.Next(entry, 11), random.Next(-9, 10) / 3.0);
    }).ToArray();
    foreach (int i in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 3, 0, 6 })
    {
        // Model the position returned by TSLab, including runs with no closed position.
        var last = trades.Where(t => t.Exit <= i).OrderBy(t => t.Exit).ThenBy(t => t.Entry).LastOrDefault();
        Check(i, last is null ? null : Position(last.Exit, last.Lots), Math.Abs(last?.Lots ?? 0));
    }
}
Console.WriteLine($"Last closed position size: {count} checks passed.");

record Trade(int Entry, int Exit, double Lots);

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
