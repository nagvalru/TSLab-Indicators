using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
state.Security = DispatchProxy.Create<ISecurity, Stub>();
var prices = (Stub)(object)state.Security;
var block = new AdaptiveAtrTrail();
int checks = 0;
double maxError = 0;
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
Check(block.Execute(null, 0), 0);
Check(Run(-1), 0);
state.First = 1;
Check(Run(0), 0);
state.First = 0;
state.End = 10;
Check(Run(10), 0);
state.End = int.MaxValue;
prices.Set(100, 101);
Check(Run(0), 99.5);
state.Mfe = .5;
Check(Run(1), 99.5);
state.Mfe = Math.BitDecrement(.5);
Check(Run(1), 99.5);
state.Mfe = Math.BitIncrement(.5);
Check(Run(1), 98); // H 102 - two ranges of size 2.
prices.Set(100, 101, 101, 101, 101, 101);
prices.H[5] = 122;
Check(Run(1), 98);
// Re-evaluate the same bar after a quote change, with the same period.
prices.L[1] = 96;
Check(Run(1), 90);
block.ATRcoef = 10;
Check(Run(1), 42);
state.Long = false;
Check(Run(1), 156);
prices.H[1] = 103;
Check(Run(1), 166);
state.Long = true;
prices.H[1] = 102;
prices.L[1] = 100;
block.ATRcoef = 2;
block.PriceType = 1;
Check(Run(1), 97);
prices.Set(100, 90);
Check(Run(1), 68); // Downward gap: true range 11, not 2.
prices.Set(100, 110);
Check(Run(1), 88);
prices.H[1] = double.NaN;
Check(Run(1), double.NaN);
state.Mfe = 0;
state.Entry = -100;
Check(Run(0), -100.5);
state.Long = false;
Check(Run(0), -99.5);
state.Entry = 100;
state.Long = true;
state.Mfe = 1;
prices.Set(100, 101, 102, 103, 104, 105);
prices.H[5] = 110;
prices.L[5] = 100;
prices.O[5] = 101;
block.FastModeATRcoef = 1;
block.CoefBigBarToATR = 3;
Check(Run(5), 97.8);
block.CoefBigBarToATR = 2.7;
Check(Run(5), 101.4);
prices.O[5] = 105;
Check(Run(5), 97.8);
state.Stop[5] = state.Stop[4] = state.Stop[3] = 103;
block.BarsForStopStep = 3;
block.StopStep = .1;
Check(Run(5), 103.103);
state.Stop[3] = Math.BitDecrement(103);
Check(Run(5), 103);
state.Stop.Clear();
prices.Set(100, 100, 100);
prices.O[2] = 99;
block.ATRperiod = 1;
block.CoefBigBarToATR = 1;
Check(Run(2), 96); // The high-low range equals the threshold.
block.CoefBigBarToATR = 0;
for (int i = 0; i < 10; i++) block.CoefBigBarToATR += .1;
Check(Run(2), 96);
block.CoefBigBarToATR = .99;
Check(Run(2), 98);
block.FastModeATRcoef = 0;
Check(Run(2), 96);

var random = new Random(273);
prices.Set(Enumerable.Range(0, 64).Select(i => 100 + random.Next(-50, 50) * .25).ToArray());
for (int i = 0; i < 64; i++)
{
    prices.O[i] += i % 3 - 1;
    prices.H[i] += random.Next(0, 6);
    prices.L[i] -= random.Next(0, 5);
}
const int first = 3;
state.First = first;
state.Entry = prices.O[first];
int comparisons = 0;
foreach (bool buy in new[] { true, false })
foreach (int period in Enumerable.Range(1, 10))
foreach (int source in Enumerable.Range(0, 5))
foreach (double factor in new[] { 1, 2, 3.75, 5, 6, 7, 8, 9, 9.95, 10 })
foreach (int mode in new[] { 0, 1, 2 })
{
    block = new AdaptiveAtrTrail
    {
        ATRperiod = period, ATRcoef = factor, PriceType = source, StopLoss = .7,
        TrailEnable = .1, CoefBigBarToATR = 1.5, FastModeATRcoef = mode == 2 ? 10 : 1,
        BarsForStopStep = mode == 0 ? 0 : mode == 1 ? 1 : 10, StopStep = .5
    };
    state.Long = buy;
    state.Stop.Clear();
    decimal sign = buy ? 1 : -1;
    for (int i = first; i < prices.C.Count; i++)
    {
        state.Mfe = i % 7 == 0 ? .1 : .25;
        if (mode > 0 && i > first) state.Stop[i] = 92 + i / 13;
        decimal start = (decimal)state.Entry;
        decimal result = start * (1 - sign * .007m);
        if (state.Mfe > .1)
        {
            decimal hi = (decimal)prices.H.Skip(first).Take(i - first + 1).Max();
            decimal lo = (decimal)prices.L.Skip(first).Take(i - first + 1).Min();
            decimal basis = source switch
            {
                1 => (decimal)prices.C[i], 2 => hi, 3 => lo, 4 => (hi + lo) / 2,
                _ => buy ? hi : lo
            };
            var spans = Enumerable.Range(1, i).TakeLast(period).Select(j =>
            {
                decimal h = (decimal)prices.H[j], l = (decimal)prices.L[j], prev = (decimal)prices.C[j - 1];
                return Math.Max(h - l, Math.Max(Math.Abs(h - prev), Math.Abs(l - prev)));
            });
            decimal atr = spans.Average();
            bool wide = (decimal)(prices.H[i] - prices.L[i]) > 1.5m * atr;
            bool favorable = sign * (decimal)(prices.C[i] - prices.O[i]) > 0;
            decimal mult = wide && favorable ? (decimal)block.FastModeATRcoef : (decimal)factor;
            result = basis - sign * mult * atr;
        }
        if (mode > 0 && i > first)
        {
            decimal old = (decimal)state.Stop[i];
            result = buy ? Math.Max(result, old) : Math.Min(result, old);
            int delay = block.BarsForStopStep;
            if (i - first >= delay && Enumerable.Range(i - delay + 1, delay).All(j => state.Stop[j] == (double)old))
                result *= 1 + .005m * sign;
        }
        double error = Math.Abs(Run(i) - (double)result);
        if (!(error <= 5e-13))
            throw new Exception($"{buy} {period} {source} {factor} {mode} {i} {Run(i):R} vs {result}");
        comparisons++;
        maxError = Math.Max(error, maxError);
    }
}
foreach (var bad in new AdaptiveAtrTrail[]
{
    new() { StopLoss = .09 }, new() { TrailEnable = .71 }, new() { PriceType = -1 },
    new() { PriceType = 5 }, new() { ATRperiod = 0 }, new() { ATRperiod = 11 },
    new() { ATRcoef = .999 }, new() { ATRcoef = 10.001 },
    new() { ATRcoef = double.NaN }, new() { FastModeATRcoef = -1 }, new() { StopStep = .51 },
    new() { CoefBigBarToATR = 4.1 }, new() { BarsForStopStep = 11 }
})
    Invalid(() => bad.Execute(position, 10));
foreach (var (name, initial, min, max, step) in new (string, double, int, int, double)[]
{
    ("ATRcoef", 2, 10, 100, .1), ("StopLoss", .5, 1, 7, .1), ("TrailEnable", .5, 1, 7, .1),
    ("CoefBigBarToATR", 0, 0, 40, .1), ("StopStep", 0, 0, 10, .05), ("FastModeATRcoef", 0, 0, 10, 1)
})
{
    block = new AdaptiveAtrTrail { BarsForStopStep = 1, FastModeATRcoef = 1, CoefBigBarToATR = .1 };
    var prop = typeof(AdaptiveAtrTrail).GetProperty(name)!;
    double raw = initial;
    int start = (int)Math.Round(initial / step);
    int last = start;
    foreach (int k in Enumerable.Range(start, max - start + 1)
                 .Concat(Enumerable.Range(min, max - min).Reverse()).Concat(Enumerable.Range(min + 1, start - min)))
    {
        raw += (k - last) * step;
        last = k;
        double exact = k / Math.Round(1 / step);
        foreach (double mfe in new[] { exact, Math.BitIncrement(exact), Math.BitDecrement(exact), .1, .7 })
        {
            state.Mfe = mfe;
            prop.SetValue(block, raw);
            double actual = Run(13);
            prop.SetValue(block, exact);
            Check(actual, Run(13));
        }
    }
}
Console.WriteLine($"AdaptiveAtrTrail {comparisons} decimal comparisons, max error {maxError:R}, {checks} exact checks.");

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
