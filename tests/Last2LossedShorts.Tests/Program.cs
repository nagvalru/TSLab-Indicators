using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new Last2LossedShorts();
var longs = new Last2LossedLongs();
if ((object)block is not (IBar2BoolHandler and ISecurityInputs and IBooleanReturns) ||
    typeof(Last2LossedShorts).GetProperties().Length != 0)
    throw new Exception("Expected a security input, Boolean output and no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

int count = 0;
int currentBar = -1;
var ledger = new List<(Trade Trade, IPosition Position)>();
var positions = Mock<IPositionsList>((method, args) =>
    method.Name == "GetClosedForBar" && (int)args![0]! == currentBar
        ? ledger.Where(p => p.Trade.Exit <= currentBar).Select(p => p.Position)
        : throw new Exception(method.Name));
var security = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? positions : throw new Exception(method.Name));

void Run(params Trade[] trades)
{
    ledger.Clear();
    foreach (var trade in trades)
    {
        ledger.Add((trade, Mock<IPosition>((method, _) => method.Name switch
        {
            "get_EntryBarNum" => trade.Entry,
            "get_ExitBarNum" => trade.Exit,
            "get_IsShort" => trade.Short,
            "get_IsLong" => !trade.Short,
            "Profit" when trade.Exit <= currentBar => trade.Net,
            _ => throw new Exception(method.Name)
        })));
    }

    foreach (int i in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 3, 0, 6 })
    {
        currentBar = i;
        var last = trades.Where(t => t.Exit <= i).OrderBy(t => t.Exit)
            .ThenBy(t => t.Entry).TakeLast(2).ToArray();
        bool expected = last.Length == 2 && last.All(t => t.Short && t.Net < 0);
        if (block.Execute(security, i) != expected)
            throw new Exception($"Bar {i}, expected {expected}. {string.Join(", ", trades.AsEnumerable())}");
        bool expectedLongs = last.Length == 2 && last.All(t => !t.Short && t.Net < 0);
        if (longs.Execute(security, i) != expectedLongs)
            throw new Exception($"Long positions at bar {i}.");
        count += 2;
    }
}

if (block.Execute(null!, 1))
    throw new Exception("Missing input.");
var a = new Trade(0, 2, true, -1);
var b = new Trade(3, 6, true, -2);
var active = new Trade(1, int.MaxValue, true, -5);
var longTrade = new Trade(0, 4, false, -1);
Run();
Run(a);
Run(a, b);
Run(a, active, b);
Run(longTrade, a, b);
Run(a, b, longTrade);
Run(a, b, longTrade with { Exit = 2 });
Run(a, b, longTrade with { Entry = 1, Exit = 2 });
Run(longTrade with { Exit = 2 }, a, b);
Run(a, b, b with { Exit = 7, Net = 0 });
foreach (var value in new[] { -double.Epsilon, -0.0, 0.0, double.Epsilon, double.NaN, 1.0 })
{
    Run(a with { Net = value }, b);
    Run(a, b with { Net = value });
}

var random = new Random(308);
for (int sample = 0; sample < 1000; sample++)
{
    Run(Enumerable.Range(0, random.Next(3, 14)).Select(_ =>
    {
        int entry = random.Next(0, 7);
        return new Trade(entry, random.Next(entry, 11), random.Next(3) != 0, random.Next(-4, 2));
    }).ToArray());
}
Console.WriteLine($"Two consecutive losing positions, both directions: {count} checks passed.");

record Trade(int Entry, int Exit, bool Short, double Net);

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
