using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new NLastDealProfit();
if ((object)block is not (IValuesHandler and IOneSourceHandler and ISecurityInputs and IDoubleReturns) ||
    block.N != 1 || typeof(NLastDealProfit).GetProperties().Length != 1 || block.Execute(null!, 1) != 0)
    throw new Exception("Expected a security input, numeric output and rank starting at 1.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

int count = 0, bar = 0, reads = 0;
var trades = new List<Trade>();
var positions = Mock<IPositionsList>((method, args) =>
{
    if (bar < 0 || block.N < 1 || (int)args![0]! != bar) throw new Exception("Unexpected lookup");
    if (method.Name == "GetLastPositionClosed" && block.N == 1)
        return Sorted().LastOrDefault()?.Position;
    if (method.Name == "GetClosedForBar" && block.N > 1)
        return trades.Select(t => t.Position);
    throw new Exception(method.Name);
});
var security = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? positions : throw new Exception(method.Name));

IEnumerable<Trade> Sorted() => trades.Where(t => t.Exit >= 0 && t.Exit <= bar)
    .OrderBy(t => t.Exit).ThenBy(t => t.Entry);

void Add(int entry, int exit, double net)
{
    var position = Mock<IPosition>((method, _) =>
    {
        if (method.Name == "get_ExitBarNum") return exit;
        if (method.Name == "get_EntryBarNum") return entry;
        if (method.Name == "Profit" && exit >= 0 && exit <= bar) { reads++; return net; }
        throw new Exception(method.Name);
    });
    trades.Add(new Trade(entry, exit, net, position));
}

void Check(int i, int n, double? explicitResult = null)
{
    bar = i;
    block.N = n;
    reads = 0;
    var eligible = Sorted().ToArray();
    bool found = n >= 1 && n <= eligible.Length;
    double expected = explicitResult ?? (found ? eligible[^n].Net : 0);
    double actual = block.Execute(security, i);
    if (!actual.Equals(expected) || reads != (found ? 1 : 0))
        throw new Exception($"Bar {i}, rank {n}, expected {expected}, got {actual}, reads {reads}.");
    count++;
}

Check(0, 0, 0);
Check(0, 1, 0);
Add(11, 15, -9);
Add(2, 6, 42);
Add(29, 31, 15);
Add(1, -1, 8);
Check(6, 0, 0);
Check(6, 1, 42);
Check(14, 2, 0);
Check(15, 2, 42);
Check(30, 1, -9);
Check(31, 3, 42);
Check(31, 4, 0);
Add(31, 31, 77);
Add(31, 31, -17);
Check(31, 1, -17);
Check(31, 2, 77);
Check(31, 3, 15);
Check(31, 4, -9);
Check(31, int.MaxValue, 0);
var random = new Random(321);
for (int sample = 0; sample < 250; sample++)
{
    trades.Clear();
    int length = random.Next(0, 20);
    for (int j = 0; j < length; j++)
    {
        int entry = random.Next(0, 9);
        Add(entry, random.Next(entry, 13), random.Next(-10, 11) / 3.0);
    }
    foreach (int i in new[] { -1, 0, 1, 4, 7, 9, 12, 12, 5, 0, 8 })
        foreach (int n in new[] { int.MinValue, -1, 0, 1, 2, 3, 4, 7, 12, 22, int.MaxValue })
            Check(i, n);
}
Console.WriteLine($"Nth closed position profit: {count} checks passed.");

record Trade(int Entry, int Exit, double Net, IPosition Position);

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
