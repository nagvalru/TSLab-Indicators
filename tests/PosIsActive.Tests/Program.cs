using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var indicator = new PosIsActive();
var intervals = new Dictionary<IPosition, (int Entry, int? Exit)>(ReferenceEqualityComparer.Instance);
int requested = -1, calls = 0, checks = 0;

IPosition Position(int first, int? last)
{
    var stub = DispatchProxy.Create<IPosition, StrictProxy>();
    intervals[stub] = (first, last);
    ((StrictProxy)(object)stub).Call = (method, args) =>
    {
        if (method.Name != "IsActiveForBar" || args is not [int i] || i != requested || i < 0)
            throw new Exception($"Unexpected query {method.Name}");
        calls++;
        var (entry, exit) = intervals[stub];
        return i >= entry && (exit == null || i < exit);
    };
    return stub;
}

void Check(IPosition? position, int bar, double expected)
{
    requested = bar;
    int before = calls;
    double actual = indicator.Execute(position, bar);
    if (expected != actual || calls != before + (position != null && bar >= 0 ? 1 : 0))
        throw new Exception($"At bar {bar}: expected {expected}, received {actual}.");
    checks++;
}

var first = Position(2, 6);
var second = Position(4, 9);
var later = Position(6, null);
Check(null, 0, 0);
Check(first, -1, 0);
Check(first, 1, 0);
Check(first, 2, 1);
Check(first, 4, 1);
Check(second, 4, 1);
Check(first, 6, 0);
Check(second, 6, 1);
Check(later, 6, 1);
Check(first, 5, 1);
Check(second, 9, 0);
Check(later, int.MaxValue, 1);
Check(Position(0, 0), 0, 0);
Check(Position(0, 1), 0, 1);
Check(Position(0, 1), 1, 0);
// A fill on a bar that has already been evaluated must change the answer.
intervals[later] = (6, 9);
Check(later, 9, 0);
intervals[later] = (6, null);
Check(later, 9, 1);
intervals[later] = (6, 9);
Check(later, 9, 0);
Check(later, 8, 1);

var random = new Random(324);
for (int sample = 0; sample < 1000; sample++)
{
    int entry = random.Next(0, 40);
    int? exit = sample % 4 == 0 ? null : random.Next(entry, 41);
    intervals[first] = (entry, exit);
    var open = new double[40];
    Array.Fill(open, 1d, entry, (exit ?? open.Length) - entry);
    for (int i = 0; i < open.Length; i++) Check(first, i, open[i]);
    foreach (int i in new[] { 39, entry, 0, 7, 7, 20 }) Check(first, i, open[i]);
}
Console.WriteLine($"Position activity: {checks} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
