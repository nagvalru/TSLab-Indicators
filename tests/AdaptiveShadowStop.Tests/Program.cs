using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
state.Security = DispatchProxy.Create<ISecurity, Stub>();
var prices = (Stub)(object)state.Security;
var block = new AdaptiveShadowStop();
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
void Setup(params double[] series)
{
    prices.C = series.ToList();
    prices.L = series.Select((_, i) => 50d + i).ToList();
    prices.H = series.Select((_, i) => 150d - i).ToList();
}
Setup(Enumerable.Repeat(100d, 30).ToArray());
Check(block.Execute(null, 0), 0);
Check(Run(-1), 0);
state.First = 8; state.End = 10;
Check(Run(7), 0); Check(Run(8), 50); Check(Run(10), 0);
state.First = 0; state.End = int.MaxValue;
foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    block = new AdaptiveShadowStop();
    Check(Run(0), buy ? 50 : 150);
    Check(Run(1), buy ? 50 : 150);
    Check(Run(14), buy ? 50 : 150);
    Check(Run(15), buy ? 51 : 149);
    Check(Run(20), buy ? 56 : 144);
    state.Stop[20] = buy ? 69 : 131;
    Check(Run(20), state.Stop[20]);
    state.Stop[20] = buy ? 49 : 151;
    Check(Run(20), buy ? 56 : 144);
    state.Stop.Clear();
    block.ERPeriod = 4;
    Check(Run(3), buy ? 50 : 150);
    Check(Run(20), buy ? 56 : 144);
    prices.C[17] = Math.BitIncrement(100);
    Check(Run(20), buy ? 56 : 144);
    prices.C[17] = 100;
    prices.C[20] = Math.BitIncrement(100);
    Check(Run(20), buy ? 68 : 132);
    prices.C[20] = 100;
}
state.Long = true;
block = new AdaptiveShadowStop { ERPeriod = 2 };
void End(double a, double b, double c)
{
    prices.C[18] = a; prices.C[19] = b; prices.C[20] = c;
}
foreach (int max in new[] { 14, 16 })
{
    block.BarsMax = max;
    End(100, 103, 102); Check(Run(20), max == 14 ? 63 : 61);
    End(100, 103, Math.BitIncrement(102)); Check(Run(20), max == 14 ? 63 : 62);
    End(100, 103, Math.BitDecrement(102)); Check(Run(20), max == 14 ? 62 : 61);
    End(0, 3 * double.Epsilon, 2 * double.Epsilon); Check(Run(20), max == 14 ? 63 : 61);
    End(-double.MaxValue, double.MaxValue, double.MaxValue); Check(Run(20), 68);
    End(100, double.NaN, 103); Check(Run(20), 71 - max);
}
prices.L[20] = double.NaN;
Check(Run(20), 0);
state.Stop[20] = 71; Check(Run(20), 71); state.Stop.Clear();
foreach (var prop in new[] { "BarsMax", "BarsMin", "ERPeriod" })
    foreach (var bad in new[] { prop == "ERPeriod" ? -1 : 0, 21 })
    {
        block = new AdaptiveShadowStop();
        typeof(AdaptiveShadowStop).GetProperty(prop)!.SetValue(block, bad);
        Invalid(() => Run(0));
    }
Console.WriteLine($"Boundary tests: {checks} OK");

// Integer reference: compare the lengths by their distances from the rational target.
// Use exact integer ticks and choose the even candidate when distances are equal.
var rng = new Random(276);
int[] ticks = Enumerable.Range(0, 55).Select(j => j < 20 ? 800 : 800 + rng.Next(-35, 36)).ToArray();
Setup(ticks.Select(t => t / 8d).ToArray());
prices.L = ticks.Select((_, i) => 50d + 0.5 * i).ToList();
prices.H = ticks.Select((_, i) => 150d - 0.5 * i).ToList();
int reference = 0;
for (int p = 0; p <= 20; p++)
for (int i = 0; i < ticks.Length; i++)
{
    int net = 0, path = 0;
    if (p > 0 && i >= p)
    {
        net = Math.Abs(ticks[i] - ticks[i-p]);
        for (int k = i; k > i-p; k--) path += Math.Abs(ticks[k] - ticks[k-1]);
    }
    for (int max = 1; max <= 20; max++)
    for (int min = 1; min <= 20; min++)
    {
        block = new AdaptiveShadowStop { BarsMax = max, BarsMin = min, ERPeriod = p };
        int n = max, error = int.MaxValue;
        if (path > 0)
            for (int len = 1; len <= 20; len++)
            {
                int distance = Math.Abs(path * len - max * (path - net) - min * net);
                if (distance < error || (distance == error && len % 2 == 0))
                {
                    n = len; error = distance;
                }
            }
        int first = Math.Max(0, i - n + 1);
        state.Long = true; Check(Run(i), 50 + 0.5 * first);
        state.Long = false; Check(Run(i), 150 - 0.5 * first);
        reference += 2;
    }
}
Console.WriteLine($"All integer parameter combinations, {reference} bars checked in both directions.");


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
