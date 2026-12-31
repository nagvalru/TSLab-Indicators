using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new ProfitDealsCount();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) ||
    typeof(ProfitDealsCount).GetProperties().Length != 0 || block.Execute(null!, 1) != 0)
    throw new Exception("Expected one security input, no settings and numeric output.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

int requested = -1, checks = 0, reads = 0;
var trades = new List<Trade>();
var positions = Mock<IPositionsList>((method, args) =>
{
    if (method.Name != "GetClosedForBar" || requested < 0 || (int)args![0]! != requested)
        throw new Exception("Only request closed positions on the selected bar.");
    // Include out-of-range records so that an accidental profit lookup fails.
    return trades.Select(t => t.Position);
});
var security = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? positions : throw new Exception(method.Name));
var empty = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? null : throw new Exception(method.Name));
if (block.Execute(empty, 1) != 0) throw new Exception("No position list.");

void Add(int exit, double profit)
{
    var position = Mock<IPosition>((method, _) =>
    {
        if (method.Name == "get_ExitBarNum") return exit;
        if (method.Name == "Profit" && exit >= 0 && exit <= requested)
        {
            reads++;
            return profit;
        }
        throw new Exception($"Invalid request for {method.Name}, exit {exit}, current bar {requested}.");
    });
    trades.Add(new Trade(exit, profit, position));
}

void Check(int bar, int expected)
{
    requested = bar;
    reads = 0;
    var value = block.Execute(security, bar);
    if (value != expected || reads != trades.Count(t => t.Exit >= 0 && t.Exit <= bar))
        throw new Exception($"Bar {bar}, expected {expected}, got {value} with {reads} profit reads.");
    checks++;
}

Check(-1, 0);
Check(0, 0);
Add(31, 674.23);
Add(-1, 10);
Add(6, 434.33);
Add(15, -648.46);
Check(5, 0);
Check(6, 1);
Check(15, 1);
Check(31, 2);
Check(14, 1);
Check(31, 2);
Add(31, 0);
Add(31, -0.0);
Add(31, -double.Epsilon);
Check(31, 2);
Add(31, double.Epsilon);
Check(31, 3);
Add(31, 100);
Check(31, 4);
Check(30, 1);
trades.Reverse();
Check(31, 4);
trades.Clear();
Add(0, 1);
Check(0, 1);
trades.Clear();
Add(0, -1);
Check(0, 0);

var random = new Random(327);
for (int sample = 0; sample < 1000; sample++)
{
    trades.Clear();
    var wins = new int[40];
    for (int j = 0; j < 20; j++)
    {
        int exit = random.Next(-1, wins.Length);
        double result = random.Next(-4, 5) * 0.125;
        Add(exit, result);
        if (exit >= 0 && result > 0) wins[exit]++;
    }
    for (int i = 1; i < wins.Length; i++) wins[i] += wins[i - 1];
    for (int i = 0; i < wins.Length; i++) Check(i, wins[i]);
    foreach (int i in new[] { 39, 20, 0, 1, 39 }) Check(i, wins[i]);
}
Console.WriteLine($"Total winning trades: {checks} checks passed.");

record Trade(int Exit, double Profit, IPosition Position);
public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
