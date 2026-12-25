using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;

// The reference scans the entire window, with no rolling state or input view.
static double[] Reference(IList<double> x, int n, int f, int s)
{
    var y = x.ToArray();
    int run = 0;
    for (int i = 0; i < x.Count; i++)
    {
        if (!double.IsFinite(x[i])) { run = 0; y[i] = double.NaN; continue; }
        if (++run <= n) continue;
        double total = 0;
        for (int j = i; j > i - n; j--) total += Math.Abs(x[j] - x[j - 1]);
        double ratio = total == 0 ? 0 : Math.Abs(x[i] - x[i - n]) / total;
        double k = Math.Pow(2 * ratio / (1 + f) + 2 * (1 - ratio) / (1 + s), 2);
        y[i] = (1 - k) * y[i - 1] + k * x[i];
    }
    return y;
}

void Compare(IList<double> actual, IList<double> expected, bool exact = false)
{
    if (actual.Count != expected.Count) throw new Exception("Length mismatch");
    checks++;
    for (int i = 0; i < actual.Count; i++)
    {
        checks++;
        if (actual[i].Equals(expected[i])) continue;
        double delta = Math.Abs(actual[i] - expected[i]);
        if (exact || !double.IsFinite(delta) || delta > 2e-11 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"Bar {i + 1}: {actual[i]:R} != {expected[i]:R}");
        maxError = Math.Max(delta, maxError);
    }
}

var h = new KaufmanAdaptiveAverage { EfficiencyPeriod = 3 };
Compare(h.Execute(Array.Empty<double>()), []);
Compare(h.Execute(new double[] { 10, 11, 12, 13 }), [10, 11, 12, 12 + 4.0 / 9]);
Compare(h.Execute(new double[] { 5, 5, 5, 5, 5 }), [5, 5, 5, 5, 5], true);
double[] sample = [10, 10, 10, 16, 10, 10, 10, 10, double.NaN, 4, 3, 2, 1, double.PositiveInfinity, 0, -1, 0, -1];
Compare(h.Execute(sample), Reference(sample, 3, 2, 30));
double[] scale = [1e15, 1, 1.01, 1.02, 1.03, 1.03, 1.03, 1.03, 1.04];
Compare(h.Execute(scale), Reference(scale, 3, 2, 30));
var rng = new Random(3703);
var prices = Enumerable.Range(0, 100001).Select(i => 100 + 8 * Math.Sin(i * .05) + rng.NextDouble()).ToArray();
foreach (var (n, f, s) in new[] { (2,1,2), (10,2,30), (20,5,50), (500,100,500), (30,9,10) })
{
    h = new() { EfficiencyPeriod = n, FastPeriod = f, SlowPeriod = s };
    var y = h.Execute(prices);
    Compare(y, Reference(prices, n, f, s));
    for (int i = 1; i <= 75; i++) Compare(h.Execute(prices[..i]), y.Take(i).ToArray(), true);
}

h = new() { EfficiencyPeriod = -1, FastPeriod = int.MaxValue, SlowPeriod = 2 };
Compare(h.Execute(sample), Reference(sample, 2, 100, 101));
h = new() { EfficiencyPeriod = int.MaxValue, FastPeriod = 0, SlowPeriod = int.MaxValue };
Compare(h.Execute(prices[..1200]), Reference(prices[..1200], 500, 1, 500));
h = new();
var sec = DispatchProxy.Create<ISecurity, TestSecurity>();
var quotes = (TestSecurity)sec;
quotes.C = prices[..400];
quotes.H = quotes.C.Select((x,i) => x + i % 3 + 2).ToArray();
quotes.L = quotes.C.Select((x,i) => x - i % 5 - 2).ToArray();
quotes.O = quotes.C.Select(x => x + 1).ToArray();
foreach (var mode in new[] { "Open", "High", "Low", "Close", "HL2", "HLC3", "OHLC4", " hlc3 ", "?", "" })
{
    h.Source = mode;
    var x = quotes.C.Select((c,i) => mode.Trim().ToUpperInvariant() switch
    {
        "OPEN" => quotes.O[i], "HIGH" => quotes.H[i], "LOW" => quotes.L[i],
        "HL2" => (quotes.H[i]+quotes.L[i])/2,
        "HLC3" => (quotes.H[i]+quotes.L[i]+c)/3,
        "OHLC4" => (quotes.O[i]+quotes.H[i]+quotes.L[i]+c)/4,
        _ => c
    }).ToArray();
    Compare(h.Execute(sec), h.Execute(x), true);
    Compare(h.Execute(sec), Reference(x, 10, 2, 30));
    Compare(h.Execute(sample), Reference(sample, 10, 2, 30));
}
var bars = prices[..80];
var saved = h.Execute(bars);
bars[^1] += 5;
var changed = h.Execute(bars);
Compare(changed.Take(79).ToArray(), saved.Take(79).ToArray(), true);
if (changed[^1] == saved[^1]) throw new Exception("Current bar missed");
bars[45] -= 50;
Compare(h.Execute(bars), Reference(bars, 10, 2, 30));
if (args.Length != 0)
{
    var real = File.ReadAllLines(args[0]).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    Compare(h.Execute(real), Reference(real, 10, 2, 30));
    Console.WriteLine($"Real closes: {real.Length}");
}
Console.WriteLine($"{checks} checks passed, max absolute error {maxError:G5}");
Console.WriteLine("Stream Execute, N=10 F=2 S=30, 31 runs per length. Appending replays the stream.");
foreach (var x in new[] { prices[..^1], prices })
{
    var durations = new double[31];
    for (int i = 0; i < 16; i++) h.Execute(x);
    long allocated = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < durations.Length; i++)
    {
        long start = Stopwatch.GetTimestamp();
        var output = h.Execute(x);
        durations[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        GC.KeepAlive(output);
    }
    long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
    Array.Sort(durations);
    Console.WriteLine($"{x.Length} bars: median {durations[15]:F3} ms, allocated {bytes / durations.Length} B/run");
}

public class TestSecurity : DispatchProxy
{
    public double[] O = [], H = [], L = [], C = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_OpenPrices" => O, "get_HighPrices" => H, "get_LowPrices" => L, "get_ClosePrices" => C,
        _ => throw new NotSupportedException(m?.Name)
    };
}
