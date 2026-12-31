using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Quotes>();
var state = (Quotes)(object)position;
ISecurity Security(params double[] closes)
{
    var instrument = DispatchProxy.Create<ISecurity, Quotes>();
    ((Quotes)(object)instrument).Set(closes);
    return instrument;
}
state.Security = Security();
var prices = (Quotes)(object)state.Security;
var block = new ExtremeAtrTrailingStop();
int checks = 0;
double Run(int i) => block.Execute(position, i);
void Check(double value, double expected)
{
    if (value != expected)
        throw new Exception($"Check {checks}: expected {expected:R}, got {value:R}");
    checks++;
}
void Invalid(Action test)
{
    try { test(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted.");
}
Check(block.Execute(null, 4), 0);
Check(Run(-1), 0);
Check(Run(0), 0);
Check(Run(1), 0);
state.Stop = 97;
Check(Run(0), 97);
state.Stop = 0;
prices.Set(100, 101);
Check(Run(1), 98); // H 102 - 2 * TR 2
state.First = 2;
Check(Run(1), 0);
state.First = 1;
state.End = 1;
Check(Run(1), 0);
state.End = int.MaxValue;
prices.Set(100, 101, 100, 100, 100, 100);
prices.L[5] = 94;
Check(Run(1), 98); // The future low must not enter the initial average.
prices.L[1] = 96;
Check(Run(1), 90); // The same index must reflect an updated price.
var original = state.Security;
state.Security = Security(100, 110);
Check(Run(1), 89); // Gap up. TR 11, high 111.
state.Security = original;
Check(Run(1), 90);
prices.Set(100, 90);
Check(Run(1), 69); // Gap down. TR 11, high 91.
state.Long = false;
Check(Run(1), 111);
state.Stop = 92;
Check(Run(1), 92);
prices.C[0] = double.NaN;
Check(Run(1), 92);
state.Stop = 0;
Check(Run(1), 0);
prices.Set(100, 100, 100, 100, 100, 100);
prices.H[5] = 92;
prices.L[5] = 90;
prices.H[1] = prices.H[2] = prices.H[3] = prices.H[4] = 100;
prices.C[5] = 91;
state.Long = true;
Check(Run(5), 94.4);
state.Stop = 98;
Check(Run(5), 98);
state.Stop = 0;
prices.H[2] = double.PositiveInfinity;
Check(Run(5), 0);
prices.H[2] = 90;
Check(Run(5), 0);
prices.Set(100, 100, 100, 100, 100, 100, 100);
prices.H[1] = 110;
Check(Run(6), 106); // New window, but the high is still measured from entry.
state.First = 2;
Check(Run(6), 97);
state.First = 1;
prices.Set(-3, -3);
prices.H[1] = prices.L[1] = -3;
Check(Run(1), -3);
prices.Set(100, 101);
block.ATRcoef = 1.234567;
Check(Run(1), 102 - 2 * 1.234567);
foreach (var bad in new[] { .999999, 7.000001, double.NaN, double.PositiveInfinity })
{
    block.ATRcoef = bad;
    Invalid(() => Run(1));
}
block.ATRcoef = 2;
foreach (int p in new[] { 4, 51 })
{
    block.ATRperiod = p;
    Invalid(() => Run(1));
}
block.ATRperiod = 5;
double input = 2;
int last = 20;
foreach (int k in Enumerable.Range(21, 50).Concat(Enumerable.Range(10, 60).Reverse()).Concat(Enumerable.Range(11, 10)))
{
    input += (k - last) * .1;
    last = k;
    block.ATRcoef = input;
    Check(Run(1), 102 - 2 * (k / 10.0));
}

var random = new Random(284);
prices.Set(Enumerable.Range(0, 68).Select(_ => 100 + random.Next(-70, 70) * .25).ToArray());
for (int i = 0; i < prices.C.Count; i++)
{
    prices.H[i] += random.Next(0, 8);
    prices.L[i] -= random.Next(0, 6);
}
state.First = 3;
double maxError = 0;
int comparisons = 0;
foreach (bool buy in new[] { true, false })
foreach (int n in Enumerable.Range(5, 46))
{
    state.Long = buy;
    block.ATRperiod = n;
    // The oracle uses decimal arithmetic and the three-part definition of TR.
    for (int i = prices.C.Count - 1; i >= state.First; i--)
    {
        decimal average = Enumerable.Range(1, i).TakeLast(n).Select(j =>
        {
            decimal h = (decimal)prices.H[j], l = (decimal)prices.L[j], prev = (decimal)prices.C[j - 1];
            return Math.Max(h - l, Math.Max(Math.Abs(h - prev), Math.Abs(l - prev)));
        }).Average();
        var window = (buy ? prices.H : prices.L).Skip(state.First).Take(i - state.First + 1);
        decimal basis = (decimal)(buy ? window.Max() : window.Min());
        foreach (int k in Enumerable.Range(10, 61))
        {
            block.ATRcoef = k / 10.0;
            state.Stop = (i + k) % 3 == 0 ? 99 : 0;
            decimal expected = basis + (buy ? -1 : 1) * average * k / 10;
            if (state.Stop != 0)
                expected = buy ? Math.Max(99, expected) : Math.Min(99, expected);
            double result = Run(i), error = Math.Abs(result - (double)expected);
            if (!(error <= 1e-13))
                throw new Exception($"{buy} {n} {k} {i}: {expected} vs {result:R}");
            maxError = Math.Max(maxError, error);
            comparisons++;
        }
    }
}
Console.WriteLine($"ExtremeAtrTrailingStop {checks} exact checks, {comparisons} decimal comparisons, max error {maxError:R}.");

public class Quotes : DispatchProxy
{
    public ISecurity? Security;
    public bool Long = true;
    public double Stop;
    public int First, End = int.MaxValue;
    public List<double> C = new(), H = new(), L = new();
    public void Set(params double[] c)
    {
        C = c.ToList();
        H = c.Select(x => x + 1).ToList();
        L = c.Select(x => x - 1).ToList();
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args)
    {
        int bar = args is { Length: > 0 } ? (int)args[0]! : 0;
        var s = (Quotes)(object)(Security ?? (ISecurity)(object)this);
        return m!.Name switch
        {
            "get_Security" => Security, "get_HighPrices" => H, "get_LowPrices" => L,
            "get_ClosePrices" => C, "get_EntryBarNum" => First,
            "IsActiveForBar" => bar >= First && bar < End, "get_IsLong" => Long,
            "GetStop" => Stop,
            "FindHighBar" => s.H.IndexOf(s.H.Skip(First).Take(bar - First + 1).Max(), First),
            "FindLowBar" => s.L.IndexOf(s.L.Skip(First).Take(bar - First + 1).Min(), First),
            _ => throw new NotSupportedException(m.Name)
        };
    }
}
