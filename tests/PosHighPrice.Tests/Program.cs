using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var indicator = new PosHighPrice();
static T Proxy<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var stub = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)stub).Call = call;
    return stub;
}
var highs = new List<double> { 990, 18, 19, 17, 19, 16, 200, 201 };
int entry = 1, exit = 6, requested = 0, calls = 0, count = 0;
int? overrideIndex = null;
IPositionInfo[] changes = [];
var security = Proxy<ISecurity>((m, _) => m.Name == "get_HighPrices" ? highs : throw new Exception(m.Name));
int Lookup(int bar)
{
    if (bar != requested || bar < entry || bar >= exit || bar >= highs.Count)
        throw new Exception("Invalid high lookup.");
    calls++;
    if (overrideIndex.HasValue) return overrideIndex.Value;
    int peak = entry;
    for (int i = entry + 1; i <= bar; i++)
        if (highs[i] >= highs[peak]) peak = i;
    return peak;
}
var position = Proxy<IPosition>((m, a) => m.Name switch
{
    "get_EntryBarNum" => entry,
    "get_ChangeInfos" => changes,
    "get_Security" => security,
    "IsActiveForBar" => (int)a![0]! >= entry && (int)a[0]! < exit,
    "FindHighBar" => Lookup((int)a![0]!),
    _ => throw new Exception(m.Name)
});
void Check(int i, double? expected = null)
{
    requested = i;
    var want = expected ?? (i < entry || i < 0 || i >= exit || i >= highs.Count
        ? 0d : highs.GetRange(entry, i-entry+1).Max());
    double actual = indicator.Execute(position, i);
    if (actual != want)
        throw new Exception($"Bar {i}, expected {want:R}, actual {actual:R}.");
    count++;
}
if (indicator.Execute(null, 0) != 0) throw new Exception("Absent position.");
count++;
foreach (int b in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, int.MaxValue, 2, 1 }) Check(b);
if (calls != 7) throw new Exception("Unexpected SDK call count.");
highs[5] = 100;
Check(5, 100);
highs[5] = 16;
Check(5, 19);
foreach (int bad in new[] { -1, 0, 6, int.MaxValue })
{
    overrideIndex = bad;
    Check(5, 0);
}
overrideIndex = null;
exit = int.MaxValue;
Check(8);
entry = -1;
Check(0, 0);
entry = exit = 1;
Check(1, 0);
// A scale-in on bar 12 must not erase the higher price on bar 11.
highs = Enumerable.Repeat(48149.3, 11).Concat(new[] { 48144.3, 48107.4, 48116.9, 48016d, 48030.1 }).ToList();
entry = 11;
exit = 15;
changes = [Proxy<IPositionInfo>((m, _) => m.Name == "get_EntryBarNum" ? 12 : throw new Exception(m.Name))];
Check(11, 48144.3);
overrideIndex = 12;
Check(12, 48144.3);
Check(13, 48144.3);
Check(14, 48144.3);
Check(15, 0);
highs[13] = 48200;
Check(14, 48200);
Check(12, 48144.3);
overrideIndex = null;
changes = [];
var random = new Random(323);
for (int sample = 0; sample < 1000; sample++)
{
    highs.Clear();
    for (int j = 0; j < 36; j++) highs.Add(random.Next(-20, 45) * .125);
    entry = random.Next(0, 36);
    exit = sample % 3 == 0 ? int.MaxValue : random.Next(entry, 37);
    for (int i = 0; i < highs.Count; i++) Check(i);
    foreach (int i in new[] { 35, 18, entry, entry, entry-1, 0 }) Check(i);
}
Console.WriteLine($"Position High: {count} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
