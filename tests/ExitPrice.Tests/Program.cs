using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new ExitPrice();
if ((object)block is not (IValuesHandler and IOneSourceHandler and IPositionInputs and IDoubleReturns) || typeof(ExitPrice).GetProperties().Length != 0)
    throw new Exception("Expected a single-position numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Position(int exit, double price, Func<bool> active) => Mock<IPosition>((m, _) =>
{
    if (m.Name == "get_ExitBarNum") return exit;
    if (m.Name == "get_IsActive") return active();
    if (m.Name == "get_ExitPrice" && !active()) return price;
    throw new Exception(m.Name);
});

int count = 0;
void Check(int bar, IPosition? position, double expected)
{
    double actual = block.Execute(position!, bar);
    if (actual != expected) throw new Exception($"Bar {bar}: expected {expected}, received {actual}.");
    count++;
}

Check(-1, null, 0);
Check(0, null, 0);
Check(2, Position(-1, 125, () => false), 0);
Check(8, Position(5, 147, () => true), 0);
Check(10, Position(10, 161, () => true), 0);
Check(20, Position(20, 179.03, () => false), 179.03);
Check(21, null, 0);
Check(22, null, 0);

// The entry block clears its output on exit. Recheck the same bar after a correction.
for (int exit = 1; exit <= 32; exit++)
    for (int entry = 0; entry < exit; entry++)
    {
        bool open = true;
        double price = 73.935 + entry * 0.125 + exit * 0.005;
        var position = Position(exit, price, () => open);
        for (int i = 0; i < entry; i++) Check(i, null, 0);
        for (int i = entry; i < exit; i++) Check(i, position, 0);
        open = false;
        Check(exit, null, price);
        Check(exit, null, price);
        open = true;
        Check(exit, position, 0);
        open = false;
        Check(exit, null, price);
        Check(exit + 1, null, 0);
    }

// A final ledger object must never reveal an exit price before the exit.
for (int exit = 0; exit <= 32; exit++)
{
    double price = Math.BitIncrement(exit - 5.0);
    var position = Position(exit, price, () => false);
    for (int bar = 34; bar >= 0; bar--)
        Check(bar, position, bar < exit ? 0 : price);
}

var a = Position(8, 14.37, () => false);
var b = Position(9, -0.75, () => false);
Check(7, a, 0);
Check(8, b, 14.37);
Check(9, null, -0.75);
Check(10, null, 0);
Check(6, a, 0);
Check(8, null, 0);
Check(7, a, 0);
Check(0, null, 0);
Check(8, null, 0);
Check(9, Position(9, 0, () => false), 0);
Check(10, Position(10, 48060.9, () => false), 48060.9);
Console.WriteLine($"Position Exit Price: {count} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
