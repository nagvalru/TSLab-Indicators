using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var indicator = new PosLowPrice();
static T Proxy<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
{
    var stub = DispatchProxy.Create<T, StrictProxy>();
    ((StrictProxy)(object)stub).Call = call;
    return stub;
}
var lows = new List<double> { -990, 18, 19, 17, 19, 17, -200, -201 };
int entry = 1, exit = 6, requested = 0, calls = 0, count = 0;
int? overrideIndex = null;
IPositionInfo[] changes = [];
var security = Proxy<ISecurity>((m, _) => m.Name == "get_LowPrices" ? lows : throw new Exception(m.Name));
int Lookup(int bar)
{
    if (bar != requested || bar < entry || bar >= exit || bar >= lows.Count)
        throw new Exception("Invalid low lookup.");
    calls++;
    if (overrideIndex.HasValue) return overrideIndex.Value;
    int bottom = entry;
    for (int i = entry + 1; i <= bar; i++)
        if (lows[i] <= lows[bottom]) bottom = i;
    return bottom;
}
var position = Proxy<IPosition>((m, a) => m.Name switch
{
    "get_EntryBarNum" => entry,
    "get_ChangeInfos" => changes,
    "get_Security" => security,
    "IsActiveForBar" => (int)a![0]! >= entry && (int)a[0]! < exit,
    "FindLowBar" => Lookup((int)a![0]!),
    _ => throw new Exception(m.Name)
});
void Check(int i, double? expected = null)
{
    requested = i;
    var want = expected ?? (i < entry || i < 0 || i >= exit || i >= lows.Count
        ? 0d : lows.GetRange(entry, i-entry+1).Min());
    double actual = indicator.Execute(position, i);
    if (actual != want)
        throw new Exception($"Bar {i}, expected {want:R}, actual {actual:R}.");
    count++;
}
if (indicator.Execute(null, 0) != 0) throw new Exception("Absent position.");
count++;
foreach (int b in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, int.MaxValue, 2, 1 }) Check(b);
if (calls != 7) throw new Exception("Unexpected SDK call count.");
lows[5] = -12;
Check(5, -12);
lows[5] = 17;
Check(5, 17);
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
// Preserve the entry low when the size changes on bar 12.
lows = Enumerable.Repeat(47900d, 9).Concat(new[] { 48022.1, 48094.5, 48054, 48047.8, 47986.8, 47910.9, 47500 }).ToList();
entry = 9;
exit = 15;
changes = [Proxy<IPositionInfo>((m, _) => m.Name == "get_EntryBarNum" ? 12 : throw new Exception(m.Name))];
Check(9, 48022.1);
Check(11, 48022.1);
overrideIndex = 12;
Check(12, 48022.1);
Check(13, 47986.8);
Check(14, 47910.9);
Check(15, 0);
lows[13] = 47800;
Check(14, 47800);
Check(12, 48022.1);
overrideIndex = null;
changes = [];
var random = new Random(325);
for (int sample = 0; sample < 1000; sample++)
{
    lows.Clear();
    for (int j = 0; j < 36; j++) lows.Add(random.Next(-20, 45) * .125);
    entry = random.Next(0, 36);
    exit = sample % 3 == 0 ? int.MaxValue : random.Next(entry, 37);
    for (int i = 0; i < lows.Count; i++) Check(i);
    foreach (int i in new[] { 35, 18, entry, entry, entry-1, 0 }) Check(i);
}
Console.WriteLine($"Position Low: {count} checks passed.");

public class StrictProxy : DispatchProxy
{
    public required Func<MethodInfo, object?[]?, object?> Call { get; set; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => Call(targetMethod!, args);
}
