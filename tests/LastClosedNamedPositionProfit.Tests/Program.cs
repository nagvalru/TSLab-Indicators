using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new LastClosedNamedPositionProfit();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) ||
    block.Name != "" || typeof(LastClosedNamedPositionProfit).GetProperties().Length != 1)
    throw new Exception("Expected a security input, numeric output and one empty name.");
var parameter = typeof(LastClosedNamedPositionProfit).GetProperty("Name")!.GetCustomAttribute<HandlerParameter>();
if (parameter is not { NotOptimized: true })
    throw new Exception("The entry signal name must not be optimized.");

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
            "get_EntrySignalName" => trade.Signal,
            "Profit" when trade.Exit <= currentBar && trade.Signal == block.Name => trade.Net,
            _ => throw new Exception(method.Name)
        })));
    }

    foreach (var signal in new[] { "A", "B", "", "a", " A", "A ", "Вход", "missing" })
    {
        block.Name = signal;
        foreach (int i in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 3, 0, 6 })
        {
            currentBar = i;
            var expected = trades.Where(t => t.Exit >= 0 && t.Exit <= i && t.Signal == signal)
                .OrderBy(t => t.Exit).ThenBy(t => t.Entry).LastOrDefault()?.Net ?? 0;
            double actual = block.Execute(security, i);
            if (!actual.Equals(expected))
                throw new Exception($"Bar {i}, '{signal}', expected {expected}, got {actual}.");
            count++;
        }
    }
}

if (block.Execute(null!, 1) != 0)
    throw new Exception("Missing input.");
var a = new Trade(0, 2, "A", 1);
var later = new Trade(1, 6, "A", -9);
var other = new Trade(4, 7, "B", 3);
var active = new Trade(2, int.MaxValue, "A", 7);
Run();
Run(a);
Run(a, active);
Run(a, later, other, active);
Run(later with { Entry = 0 }, a with { Entry = 1 }, other);
Run(a, later with { Net = 0 });
Run(a, later with { Exit = 2 });
Run(later with { Exit = 2 }, a);
Run(a, a with { Net = 4 });
Run(a with { Exit = -1 });
Run(a, a with { Signal = "a", Net = 2 }, a with { Signal = " A", Net = 3 },
    a with { Signal = "A ", Net = 4 }, a with { Signal = "", Net = 5 }, a with { Signal = "Вход", Net = 6 });
foreach (var value in new[] { -double.Epsilon, -0.0, 0.0, double.Epsilon, double.NaN, 1.0, -1.0 })
    Run(a, later with { Net = value }, other);

var random = new Random(317);
string[] names = ["A", "B", "", "a", " A", "A ", "Вход"];
for (int sample = 0; sample < 1000; sample++)
{
    Run(Enumerable.Range(0, random.Next(1, 14)).Select(_ =>
    {
        int entry = random.Next(0, 7);
        return new Trade(entry, random.Next(entry, 11), names[random.Next(names.Length)], random.Next(-9, 10) / 3.0);
    }).ToArray());
}
Console.WriteLine($"Last closed position profit by entry name: {count} checks passed.");

record Trade(int Entry, int Exit, string Signal, double Net);

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
