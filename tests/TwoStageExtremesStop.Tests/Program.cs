using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
state.Security = DispatchProxy.Create<ISecurity, Stub>();
var prices = (Stub)(object)state.Security;
var block = new TwoStageExtremesStop();
int checks = 0;
void Check(double value, double expected, string message = "")
{
    if (!value.Equals(expected))
        throw new Exception($"{checks} {message} expected {expected:R}, got {value:R}");
    checks++;
}
void Invalid(Action test)
{
    try { test(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted.");
}
double Run(int i) => block.Execute(position, i);
prices.L = Enumerable.Range(0, 40).Select(i => 50d + i).ToList();
prices.H = Enumerable.Range(0, 40).Select(i => 150d - i).ToList();
Check(block.EntryBars, 5);
Check(block.TrailBars, 15);
Check(block.TrailEnable, 0.5);
Check(block.Execute(null, 0), 0);
Check(Run(-1), 0);
foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    foreach (double mfe in new[] { 0.0, 0.5, 0.6 })
    {
        state.Mfe = mfe;
        prices.L = new() { 50 };
        prices.H = new() { 150 };
        Check(Run(0), buy ? 50 : 150);
        prices.L.Add(10);
        prices.H.Add(190);
        Check(Run(0), buy ? 50 : 150);
        prices.L[1] = 20;
        prices.H[1] = 180;
        Check(Run(0), buy ? 50 : 150);
    }
    prices.L = Enumerable.Range(0, 40).Select(i => 50d + i).ToList();
    prices.H = Enumerable.Range(0, 40).Select(i => 150d - i).ToList();
    state.First = 15;
    Check(Run(14), 0);
    state.End = 23;
    Check(Run(23), 0);
    state.End = int.MaxValue;
    foreach (int i in Enumerable.Range(1, 7))
    {
        double threshold = i / 10.0;
        foreach (double setting in new[] { threshold, 0.1 + (i - 1) * 0.1, 0.7 - (7 - i) * 0.1 })
        {
            block.TrailEnable = setting;
            state.Mfe = Math.BitDecrement(threshold);
            Check(Run(20), buy ? 61 : 139);
            state.Mfe = threshold;
            Check(Run(20), buy ? 61 : 139);
            state.Mfe = Math.BitIncrement(threshold);
            Check(Run(20), buy ? 56 : 144);
            state.Stop[20] = buy ? 99 : 101;
            Check(Run(20), buy ? 99 : 101);
            state.Mfe = threshold;
            Check(Run(20), buy ? 61 : 139);
            state.Stop.Clear();
        }
    }
    block.TrailEnable = 0.245;
    state.Mfe = 0.244;
    Check(Run(20), buy ? 61 : 139);
    state.Mfe = 0.246;
    Check(Run(20), buy ? 56 : 144);
    state.First = 0;
}
foreach (double x in new[] { -0.5, 0.099999, 0.70001, double.PositiveInfinity, double.NaN })
{
    block.TrailEnable = x;
    Invalid(() => Run(2));
}
block.TrailEnable = 0.5;
foreach (int k in new[] { 0, 21, int.MaxValue })
{
    block.EntryBars = k;
    Invalid(() => Run(1));
    block.EntryBars = 5;
    block.TrailBars = k;
    Invalid(() => Run(1));
    block.TrailBars = 15;
}
state.Mfe = 1;
state.Long = true;
state.Stop[39] = 90;
prices.L[39] = double.NaN;
Check(Run(39), 90);
state.Stop.Clear();
Check(Run(39), 0);
Check(Run(40), 0);
var rng = new Random(279);
prices.L = Enumerable.Range(0, 64).Select(i => rng.Next(50, 1400) / 10d).ToList();
prices.H = prices.L.Select(x => x + 7).ToList();
foreach (bool buy in new[] { true, false })
foreach (int start in Enumerable.Range(1, 20))
foreach (int trail in Enumerable.Range(1, 20))
foreach (int first in new[] { 0, 1, 3, 5, 20, 33 })
{
    state.Long = buy;
    state.First = first;
    block.EntryBars = start;
    block.TrailBars = trail;
    var row = buy ? prices.L : prices.H;
    for (int i = first; i < row.Count; i++)
    {
        foreach (double mfe in new[] { 0.49, 0.5, 0.51 })
        {
            state.Mfe = mfe;
            var subset = mfe <= 0.5 ? row.Take(first + 1).TakeLast(start) : row.Take(i + 1).TakeLast(trail);
            double result = buy ? subset.Min() : subset.Max();
            Check(Run(i), result);
            double stop = rng.Next(25, 115);
            state.Stop[i] = stop;
            if (mfe > 0.5 && (buy ? stop > result : stop < result)) result = stop;
            Check(Run(i), result);
            state.Stop.Clear();
        }
    }
}
Console.WriteLine($"Two-stage stop checks passed: {checks}");

public class Stub : DispatchProxy
{
    public ISecurity? Security;
    public bool Long = true;
    public double Entry = 100, Mfe;
    public int First, End = int.MaxValue;
    public List<double> O = new(), C = new(), H = new(), L = new();
    public Dictionary<int, double> Stop = new();
    public void Set(params double[] c)
    {
        C = c.ToList();
        O = c.ToList();
        H = c.Select(x => x + 1).ToList();
        L = c.Select(x => x - 1).ToList();
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args)
    {
        int bar = args is { Length: > 0 } ? (int)args[0]! : 0;
        var s = (Stub)(object)(Security ?? (ISecurity)(object)this);
        return m!.Name switch
        {
            "get_Security" => Security, "get_HighPrices" => H, "get_LowPrices" => L,
            "get_ClosePrices" => C, "get_OpenPrices" => O, "get_EntryBarNum" => First,
            "IsActiveForBar" => bar >= First && bar < End, "get_IsLong" => Long,
            "get_EntryPrice" => Entry, "OpenMFEPct" => Mfe, "GetStop" => Stop.GetValueOrDefault(bar),
            "FindHighBar" => s.H.IndexOf(s.H.Skip(First).Take(bar - First + 1).Max(), First),
            "FindLowBar" => s.L.IndexOf(s.L.Skip(First).Take(bar - First + 1).Min(), First),
            _ => throw new NotSupportedException(m.Name)
        };
    }
}
