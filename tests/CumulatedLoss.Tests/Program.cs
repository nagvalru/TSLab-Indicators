using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new CumulatedLoss();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) || typeof(CumulatedLoss).GetProperties().Length != 0)
    throw new Exception("Expected a single-instrument numeric handler with no settings.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

static IPosition Closed(int exit, double profit) => Mock<IPosition>((m, _) => m.Name switch
{
    "get_ExitBarNum" => (object)exit,
    "Profit" => profit,
    _ => throw new Exception($"Unexpected position lookup: {m.Name}")
});

var requested = new List<int>();
ISecurity Instrument(Func<int, IEnumerable<IPosition>> history)
{
    var positions = Mock<IPositionsList>((m, args) =>
    {
        if (m.Name != "GetClosedForBar" || args is not [int bar] || bar < 0)
            throw new Exception($"Unexpected list lookup: {m.Name}");
        requested.Add(bar);
        return history(bar);
    });
    return Mock<ISecurity>((m, _) => m.Name == "get_Positions" ? positions : throw new Exception(m.Name));
}
void Check(ISecurity source, int bar, double expected)
{
    int previous = requested.Count;
    double actual = block.Execute(source, bar);
    if (expected != actual || requested.Count != previous + 1 || requested[^1] != bar)
        throw new Exception($"Bar {bar}: expected {expected}, received {actual}.");
}

var empty = Instrument(_ => []);
if (block.Execute(null!, 0) != 0 || block.Execute(empty, -1) != 0 ||
    block.Execute(Mock<ISecurity>((_, _) => null), 0) != 0 || requested.Count != 0)
    throw new Exception("Missing context or negative bar.");
Check(empty, 0, 0);
Check(Instrument(_ => [Closed(0, -0.25)]), 0, -0.25);
Check(Instrument(_ => [Closed(1, -double.Epsilon), Closed(1, double.Epsilon)]), 1, -double.Epsilon);

// First close in the BTCUSDT journal is a loss. The next trade is profitable.
// Returning the latest entry bar would yield 2 and then 7 instead of the loss.
const double loss = -220.09230850458079;
var pair = Instrument(bar => bar switch
{
    < 19 => [],
    < 27 => [Closed(19, loss)],
    _ => [Closed(27, 293.1548999999869), Closed(19, loss)]
});
Check(pair, 18, 0);
Check(pair, 19, loss);
Check(pair, 27, loss);
Check(pair, 34, loss);
Check(pair, 0, 0);

double revised = -6.5;
var onOneBar = Instrument(bar => bar < 5 ? [] :
    [Closed(5, revised), Closed(5, -2.25), Closed(5, 0), Closed(5, 9.5)]);
Check(onOneBar, 5, -8.75);
Check(pair, 5, 0);
Check(onOneBar, 5, -8.75);
revised = 10;
Check(onOneBar, 5, -2.25);
Check(onOneBar, 4, 0);
Check(onOneBar, 6, -2.25);

// Never read the realized result of a position from a later bar.
var pending = Mock<IPosition>((m, _) => m.Name == "get_ExitBarNum" ? 9 : throw new Exception("Future result."));
Check(Instrument(_ => [pending, Closed(4, -2)]), 8, -2);

// Independent event-by-event totals, exact in binary. Shuffle concurrent exits,
// append winning trades, and repeat the queries backwards on the same instance.
var rows = new List<IPosition>();
double[] totals = new double[128];
var snapshots = new List<IPosition[]>();
for (int bar = 0; bar < totals.Length; bar++)
{
    totals[bar] = bar == 0 ? 0 : totals[bar - 1];
    for (int j = 0; j < bar % 5; j++)
    {
        double result = ((bar * 7 + j * 3) % 17 - 8) / 4.0;
        rows.Add(Closed(bar, result));
        totals[bar] += Math.Min(0, result);
    }
    snapshots.Add(bar % 2 == 0 ? rows.ToArray() : rows.AsEnumerable().Reverse().ToArray());
}
var mixed = Instrument(bar => snapshots[bar]);
for (int bar = 0; bar < totals.Length; bar++) Check(mixed, bar, totals[bar]);
for (int bar = totals.Length - 1; bar >= 0; bar--) Check(mixed, bar, totals[bar]);
Console.WriteLine($"Cumulative Loss: {requested.Count} historical queries and 3 context checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
