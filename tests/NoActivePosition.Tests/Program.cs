using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new NoActivePosition();
if ((object)block is not IBar2BoolHandler || typeof(NoActivePosition).GetProperties().Length != 0 ||
    block.Execute(null!, 1))
    throw new Exception("Expected a security input, boolean output and no parameters.");

static T Mock<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var proxy = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)proxy).Call = call;
    return proxy;
}

int count = 0, bar = 0, reads = 0;
var trades = new List<(int Entry, int? Exit)>();
var position = Mock<IPosition>((m, _) => throw new Exception(m.Name));
var positions = Mock<IPositionsList>((method, args) =>
{
    if (method.Name != "GetActiveForBar" || bar < 0 || (int)args![0]! != bar)
        throw new Exception(method.Name);
    reads++;
    return trades.Where(t => t.Entry <= bar && (!t.Exit.HasValue || t.Exit > bar))
        .Select(t => position).ToArray();
});
var security = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? positions : throw new Exception(method.Name));
var missing = Mock<ISecurity>((method, _) =>
    method.Name == "get_Positions" ? null : throw new Exception(method.Name));
if (block.Execute(missing, 0)) throw new Exception("Missing positions cannot allow entry.");

void Check(int i, bool expected)
{
    bar = i;
    reads = 0;
    bool actual = block.Execute(security, i);
    if (actual != expected || reads != (i < 0 ? 0 : 1))
        throw new Exception($"Bar {i}, expected {expected}, got {actual}, reads {reads}.");
    count++;
}

Check(-1, false);
Check(0, true);
trades.Add((2,6)); trades.Add((4,8));
for(int i=0;i<9;i++) Check(i, i<2 || i>=8);
trades.Add((8,null)); Check(8, false);
trades.RemoveAt(2); Check(8, true);
trades.Add((8,8)); Check(8, true);
trades.Add((8,null)); Check(int.MaxValue, false);
Check(0, true);
var random = new Random(322);
for (int sample = 0; sample < 1000; sample++)
{
    trades.Clear();
    var delta = new int[30];
    int length = random.Next(0, 15);
    for (int j = 0; j < length; j++)
    {
        int entry = random.Next(0, 23);
        int? exit = random.Next(4)==0 ? null : random.Next(entry, 30);
        trades.Add((entry,exit));
        delta[entry]++;
        if (exit is int end) delta[end]--;
    }
    for(int i=1;i<delta.Length;i++)delta[i]+=delta[i-1];
    for(int i=0;i<delta.Length;i++)Check(i, delta[i]==0);
    foreach(int i in new[]{29,28,12,3,3,0,9})Check(i,delta[i]==0);
}
Console.WriteLine($"No active position: {count} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
