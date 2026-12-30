using System.Reflection;
using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}
var feed = DispatchProxy.Create<ISecurity, Prices>();
var inputs = (Prices)feed;
double[] Run(double[] h, double[] l, int a = 5, int b = 34, int chart = 0, IContext? ctx = null)
{
    inputs.H = h;
    inputs.L = l;
    var block = new WilliamsZoneTrade { Period1 = a, Period2 = b, Chart = chart, Context = ctx! };
    return block.Execute(feed).ToArray();
}

var defaults = new WilliamsZoneTrade();
Require(defaults.Period1 == 5 && defaults.Period2 == 34 && defaults.Chart == 1, "defaults");
Require(Run([], []).Length == 0, "empty");
foreach (var value in new[] { 48424.3, 0, -0.3, double.MaxValue, double.Epsilon })
{
    var flat = Enumerable.Repeat(value, 236).ToArray();
    foreach (var z in Run(flat, flat)) Require(z == 0, "constant");
}
var up = Enumerable.Range(100, 160).Select(i => (double)i).ToArray();
var ramp = Run(up, up);
for (int i = 0; i < ramp.Length; i++)
    Require(ramp[i] == (i is >= 5 and <= 33 ? 1 : 0), "carry unchanged AC");
foreach (var price in new[] { 101.0, -1.0, 0.0, 1e-310, 1e305 })
foreach (int dir in new[] { 1, -1 })
{
    var h = Enumerable.Repeat(price, 110).ToArray();
    var l = h.ToArray();
    if (dir == 1) h[38] = Math.BitIncrement(price);
    else l[38] = Math.BitDecrement(price);
    var result = Run(h, l);
    Require(result[38] == dir && result[43] == -dir && result[72] == dir, "one-sided ULP");
}
var sparse = new double[110];
sparse[0] = double.MaxValue;
sparse[38] = double.Epsilon;
// The last huge negative AO at 33 still contributes to the change in AC at 38.
Require(Run(sparse, sparse)[38] == 0, "last AO in signal average");
sparse[38] = 0;
sparse[39] = double.Epsilon;
Require(Run(sparse, sparse)[39] == 1, "full exponent range");
var gap = up.ToArray();
gap[46] = double.NaN;
var restarted = Run(gap, up);
Require(double.IsNaN(restarted[46]) && restarted[..46].SequenceEqual(ramp[..46]), "gap");
Require(restarted[47..].SequenceEqual(Run(up[47..], up[47..])), "fresh start");
gap[46] = double.PositiveInfinity;
Require(Run(gap, up).SequenceEqual(restarted), "infinity");
gap[46] = 0;
Require(Run(gap, up).SequenceEqual(restarted), "invalid high");
foreach (var (a, b) in new[] { (4, 34), (5, 101), (101, 100), (6, 0) })
{
    try { Run([], [], a, b); }
    catch (ArgumentOutOfRangeException) { checks++; continue; }
    throw new Exception("invalid period");
}

// Exact window sums on prices in eighths. The common unit is divisible
// by every window size. Compute AC directly from the last five AO values.
var random = new Random(531);
int[] lows = Enumerable.Range(0, 267).Select(i => i is > 105 and < 230 ? 807 : random.Next(780, 840)).ToArray();
int[] highs = lows.Select((p, i) => i is > 105 and < 230 ? p : p + random.Next(6)).ToArray();
double[] high = highs.Select(x => x / 8.0).ToArray(), low = lows.Select(x => x / 8.0).ToArray();
BigInteger unit = BigInteger.One;
for (int i = 2; i <= 100; i++) unit *= i;
var means = new BigInteger[101, high.Length];
for (int period = 5; period <= 100; period++)
for (int i = 0; i < high.Length; i++)
{
    int sum = 0;
    for (int j = Math.Max(0, i - period + 1); j <= i; j++) sum += highs[j] + lows[j];
    means[period, i] = unit * sum / Math.Min(period, i + 1);
}
for (int a = 5; a <= 100; a++)
for (int b = 5; b <= 100; b++)
{
    var zones = Run(high, low, a, b);
    int da = 0, dc = 0;
    BigInteger prev = 0, prevAc = 0;
    for (int i = 0; i < high.Length; i++)
    {
        BigInteger ao = means[a, i] - means[b, i];
        BigInteger ac = ao * 5;
        for (int j = Math.Max(0, i - 4); j <= i; j++) ac -= means[a, j] - means[b, j];
        if (ao != prev) da = ao.CompareTo(prev);
        if (ac != prevAc) dc = ac.CompareTo(prevAc);
        prev = ao;
        prevAc = ac;
        Require(zones[i] == (da == dc ? da : 0), "independent window sums");
    }
}
foreach (int size in new[] { 1, 4, 5, 6, 33, 34, 35, 38, 39, 40, 100, 152, 267 })
    Require(Run(high[..size], low[..size]).SequenceEqual(Run(high, low)[..size]), "prefix");
var ctx = DispatchProxy.Create<IContext, Drawing>();
var visible = Run(high, low, 5, 34, 1, ctx);
Require(Drawing.Panes == 1 && Drawing.Lists == 1 && Drawing.Colors.SequenceEqual(
    visible.Select(v => (TSLab.Script.Color)(v > 0 ? 0x018717 : v < 0 ? 0xFF1818 : 0x8B8B8B))), "colors");
Require(visible.SequenceEqual(Run(high, low, 5, 34, 0, ctx)), "no chart");
Drawing.Optimize = true;
Require(visible.SequenceEqual(Run(high, low, 5, 34, 1, ctx)) && Drawing.Panes == 1, "no chart in optimization");
Console.WriteLine($"Williams AO and AC Zones passed {checks} checks.");

public class Drawing : DispatchProxy
{
    public static bool Optimize;
    public static int Panes, Lists;
    public static List<TSLab.Script.Color> Colors = new();
    protected override object? Invoke(MethodInfo? m, object?[]? args)
    {
        switch (m!.Name)
        {
            case "get_IsOptimization": return Optimize;
            case "get_IsPortfolioTesting": return false;
            case "CreateGraphPane": Panes++; return Create(m.ReturnType, typeof(Drawing));
            case "AddList": Lists++; return Create(m.ReturnType, typeof(Drawing));
            case "SetColor":
                if ((int)args![0]! != Colors.Count) throw new Exception("wrong index");
                Colors.Add((TSLab.Script.Color)args[1]!);
                return null;
            default: throw new NotSupportedException(m.Name);
        }
    }
}

public class Prices : DispatchProxy
{
    public double[] H = [], L = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => H,
        "get_LowPrices" => L,
        "get_Symbol" => "Demo",
        _ => throw new NotSupportedException(m?.Name)
    };
}
