using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new LossIn3LastTrades();
if ((object)block is not (IBar2BoolHandler and ISecurityInputs and IBooleanReturns) ||
    typeof(LossIn3LastTrades).GetProperties().Length != 0)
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
        ? ledger.Select(p => p.Position)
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
            "get_EntryBarNum" => (object)trade.Entry,
            "get_ExitBarNum" => (object)trade.Exit,
            "Profit" when trade.Exit <= currentBar => trade.Net,
            _ => throw new Exception(method.Name)
        })));
    }

    foreach (int i in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 8, 3, 0, 6 })
    {
        currentBar = i;
        var last = trades.Where(t => t.Exit >= 0 && t.Exit <= i).OrderBy(t => t.Exit)
            .ThenBy(t => t.Entry).TakeLast(3).ToArray();
        bool expected = last.Length == 3 && last.All(t => t.Net < 0);
        if (block.Execute(security, i) != expected)
            throw new Exception($"Bar {i}, expected {expected}. {string.Join(", ", trades.AsEnumerable())}");
        count++;
    }
}

if (block.Execute(null!, 1))
    throw new Exception("Missing input.");
var a = new Trade(0, 2, false, -1);
var b = new Trade(3, 6, false, -2);
var active = new Trade(1, int.MaxValue, false, -5);
var longTrade = new Trade(0, 4, true, -1);
var c = new Trade(4, 7, false, -3);
Run();
Run(a);
Run(a, b);
Run(a, b, active);
Run(a, b, active, active);
Run(a, b, c);
Run(a, active, b, c);
Run(a, b, c, active);
Run(active, c, a, b);
Run(longTrade, a, b, c);
Run(longTrade with { Exit = 8 }, a, b, c);
Run(a, b, c, longTrade with { Exit = 2 });
Run(a, b, c, longTrade with { Entry = 1, Exit = 2 });
Run(longTrade with { Exit = 2 }, a, b, c);
Run(a, b, c, c with { Exit = 8, Net = 0 });
Run(a with { Long = true }, b, c);
Run(a, b with { Long = true }, c);
Run(a, b, c with { Long = true });
foreach (var value in new[] { -double.Epsilon, -0.0, 0.0, double.Epsilon, double.NaN, 1.0 })
{
    Run(a with { Net = value }, b, c);
    Run(a, b with { Net = value }, c);
    Run(a, b, c with { Net = value });
}

// Emulate mixed directions, open positions, reversed exits and a tie at the cutoff.
Run(a with { Net = 2, Exit = 4 }, a, b, c);
Run(a, b, c, a with { Exit = 1, Net = 1 });
Run(a, b, c, a with { Exit = -1, Net = 1 });
Run(a, a with { Net = 1 }, b, c);
Run(a with { Net = 1 }, a, b, c);
Run(a with { Net = 1 }, a with { Entry = 1 }, b, c);
Run(a, longTrade, active, b, c with { Net = -double.Epsilon });
Run(a, b with { Long = true }, c with { Long = true });
var random = new Random(319);
for (int sample = 0; sample < 1000; sample++)
{
    Run(Enumerable.Range(0, random.Next(3, 14)).Select(_ =>
    {
        int entry = random.Next(0, 7);
        return new Trade(entry, random.Next(entry, 11), random.Next(3) == 0, random.Next(-4, 2));
    }).ToArray());
}
Console.WriteLine($"Three consecutive losing positions: {count} checks passed.");

record Trade(int Entry, int Exit, bool Long, double Net);

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
