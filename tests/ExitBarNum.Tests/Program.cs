using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new ExitBarNum();
if ((object)block is not (IValuesHandler and IOneSourceHandler and IPositionInputs and IDoubleReturns) || typeof(ExitBarNum).GetProperties().Length != 0)
    throw new Exception("Expected a single-position numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(int exit, Func<bool> active) => Mock<IPosition>((m, _) =>
{
    if (m.Name == "get_ExitBarNum") return exit;
    if (m.Name == "get_IsActive") return active();
    throw new Exception(m.Name);
});

int count = 0;
void Check(int bar, IPosition? position, int expected)
{
    double actual = block.Execute(position!, bar);
    if (actual != expected) throw new Exception($"Bar {bar}: expected {expected}, received {actual}.");
    count++;
}

Check(-1, null, 0);
Check(0, null, 0);
Check(2, Position(-1, () => false), 0);
Check(8, Position(5, () => true), 0);
Check(10, Position(10, () => true), 0);
Check(20, Position(20, () => false), 20);
Check(21, null, 0);
Check(22, null, 0);

// The entry block clears its output on exit. Only its own previous position counts.
for (int exit = 1; exit <= 32; exit++)
    for (int entry = 0; entry < exit; entry++)
    {
        bool open = true;
        var position = Position(exit, () => open);
        for (int i = 0; i < entry; i++) Check(i, null, 0);
        for (int i = entry; i < exit; i++) Check(i, position, 0);
        open = false;
        Check(exit, null, exit);
        Check(exit, null, exit);
        open = true;
        Check(exit, position, 0);
        open = false;
        Check(exit, null, exit);
        Check(exit + 1, null, 0);
    }

// An already closed object supplied directly must never reveal a future exit.
for (int exit = 0; exit <= 32; exit++)
{
    var position = Position(exit, () => false);
    for (int bar = 34; bar >= 0; bar--)
        Check(bar, position, bar < exit ? 0 : exit);
}

var a = Position(8, () => false);
var b = Position(9, () => false);
Check(7, a, 0);
Check(8, b, 8);
Check(9, null, 9);
Check(10, null, 0);
Check(6, a, 0);
Check(8, null, 0);
Check(7, a, 0);
Check(0, null, 0);
Check(8, null, 0);
Console.WriteLine($"Position Exit Bar Number: {count} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
