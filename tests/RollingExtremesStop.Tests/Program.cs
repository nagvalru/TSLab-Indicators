using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
state.Security = DispatchProxy.Create<ISecurity, Stub>();
var prices = (Stub)(object)state.Security;
var block = new RollingExtremesStop();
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
Check(block.Period, 15);
Check(block.MaxStopLoss, 0);
Check(block.Execute(null, 0), 0);
Check(Run(-1), 0);
foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    foreach (var (i, start) in new[] { (0, 0), (1, 0), (3, 0), (4, 0), (5, 0), (8, 0), (14, 0), (15, 1), (20, 6) })
        Check(Run(i), buy ? 50 + start : 150 - start);
    state.First = 3;
    Check(Run(2), 0);
    Check(Run(3), buy ? 50 : 150);
    Check(Run(4), buy ? 50 : 150);
    Check(Run(6), buy ? 50 : 150);
    Check(Run(7), buy ? 50 : 150);
    state.First = 12;
    Check(Run(12), buy ? 50 : 150);
    Check(Run(13), buy ? 50 : 150);
    block.MaxStopLoss = 5;
    Check(Run(12), buy ? 95 : 105);
    state.Stop[12] = buy ? 99 : 101;
    Check(Run(12), state.Stop[12]);
    state.Stop[12] = buy ? 92 : 108;
    Check(Run(12), buy ? 95 : 105);
    state.Stop.Clear();
    block.MaxStopLoss = 0;
    state.First = 0;
}
foreach (int n in new[] { 0, 21 })
{
    block.Period = n;
    Invalid(() => Run(2));
}
block.Period = 15;
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -0.01, 500.01 })
{
    block.MaxStopLoss = x;
    Invalid(() => Run(2));
}
block.MaxStopLoss = 0;
state.Long = true;
state.End = 7;
Check(Run(7), 0);
state.End = int.MaxValue;
state.Stop[39] = 90;
prices.L[39] = double.NaN;
Check(Run(39), 90);
state.Stop.Clear();
var rng = new Random(278);
prices.L = Enumerable.Range(0, 64).Select(i => rng.Next(50, 1400) / 10d).ToList();
prices.H = prices.L.Select(x => x + 7).ToList();
foreach (bool buy in new[] { true, false })
foreach (int size in Enumerable.Range(1, 20))
foreach (int first in new[] { 0, 1, 3, 8, 15, 20, 33 })
foreach (double cap in new[] { 0, 0.125, 1, 5, 49.5, 500 })
{
    block.Period = size;
    block.MaxStopLoss = cap;
    state.Long = buy;
    state.First = first;
    // Independent reference walks backwards, always taking the most recent n bars.
    int n = size;
    for (int i = first; i < prices.L.Count; i++)
    {
        var series = (buy ? prices.L : prices.H).Take(i + 1).Reverse().Take(n);
        double value = buy ? series.Min() : series.Max();
        if (cap > 0 && (buy ? 100 - value : value - 100) > cap)
            value = buy ? 100 - cap : 100 + cap;
        state.Stop[i] = 0;
        Check(Run(i), value);
        foreach (double old in new[] { 70d, 99d, 101d, 135d })
        {
            state.Stop[i] = old;
            Check(Run(i), (buy ? value < old : value > old) ? old : value);
        }
    }
}
state.Stop.Clear();
state.First = 0;
block.Period = 15;
block.MaxStopLoss = 0;
foreach (bool buy in new[] {true,false})
{
    state.Long = buy;
    prices.L = new() {50};
    prices.H = new() {150};
    Check(Run(0), buy ? 50 : 150);
    prices.L.Add(10);
    prices.H.Add(190);
    Check(Run(0), buy ? 50 : 150);
    Check(Run(1), buy ? 10 : 190);
    prices.L[1] = 20;
    prices.H[1] = 180;
    Check(Run(0), buy ? 50 : 150);
    Check(Run(1), buy ? 20 : 180);
}
Console.WriteLine($"Pilot checks passed: {checks}");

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
