using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
static ISecurity Feed(Bar[] rows)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var proxy = (Prices)instrument;
    proxy.H = rows.Select(b => b.H).ToArray();
    proxy.L = rows.Select(b => b.L).ToArray();
    proxy.C = rows.Select(b => b.C).ToArray();
    return instrument;
}

// Build full series in decimal and average slices independently of the circular buffers.
static double[] Expected(Bar[] bars, int k, int s, int d, bool signal)
{
    var raw = new List<decimal>();
    var main = new List<decimal>();
    var averages = new List<decimal>();
    var output = new double[bars.Length];
    decimal ema = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        if (!bars[i].Valid)
        {
            raw.Clear();
            main.Clear();
            averages.Clear();
            output[i] = double.NaN;
            continue;
        }
        var window = bars[Math.Max(i - k + 1, i - raw.Count)..(i + 1)];
        decimal hi = (decimal)window.Max(b => b.H), lo = (decimal)window.Min(b => b.L);
        raw.Add(hi == lo ? 50 : 100 * ((decimal)bars[i].C - lo) / (hi - lo));
        decimal mean = raw.TakeLast(s).Average();
        ema = raw.Count == 1 ? mean : ((s - 1) * ema + 2 * mean) / (s + 1);
        main.Add(2 * mean - ema);
        averages.Add(main.TakeLast(d).Average());
        output[i] = (double)(signal ? 2 * averages[^1] - averages.TakeLast(d).Average() : main[^1]);
    }
    return output;
}

var block = new LagCompensatedStochastic();
if ((block.Kperiod, block.Slowing, block.Dperiod, block.SignalLine) != (5, 3, 3, false))
    throw new Exception("Defaults");

var rng = new Random(252);
var bars = Enumerable.Range(0, 94).Select(i =>
{
    double c = rng.Next(-125, 150);
    return new Bar(c + rng.Next(8), c - rng.Next(8), c);
}).ToArray();
bars[25] = new Bar(double.NaN, 1, 2);
bars[40] = new Bar(2, double.NegativeInfinity, 2);
bars[41] = new Bar(3, 1, double.NaN);
bars[64] = new Bar(4, 2, 5);
Array.Fill(bars, new Bar(2, 2, 2), 65, 12);
var feed = Feed(bars);
double largestError = 0;
foreach (int k in Enumerable.Range(1, 10))
foreach (int s in Enumerable.Range(1, 10))
foreach (int d in Enumerable.Range(1, 20))
foreach (bool signal in new[] { false, true })
{
    var test = new LagCompensatedStochastic { Kperiod = k, Slowing = s, Dperiod = d, SignalLine = signal };
    var expected = Expected(bars, k, s, d, signal);
    var actual = test.Execute(feed);
    if (actual.Count != expected.Length) throw new Exception("Length");
    for (int i = 0; i < actual.Count; i++)
    {
        checkedBars++;
        if (double.IsNaN(actual[i]) && double.IsNaN(expected[i])) continue;
        double error = Math.Abs(actual[i] - expected[i]);
        if (!(error < 1e-10)) throw new Exception($"{k}/{s}/{d}/{signal} at {i}: {actual[i]} vs {expected[i]}");
        largestError = Math.Max(error, largestError);
    }
    if (!test.Execute(Feed(bars[..53])).SequenceEqual(actual.Take(53))) throw new Exception("Prefix");
    if (!test.Execute(Feed(bars[42..])).SequenceEqual(actual.Skip(42))) throw new Exception("Gap");
}

var step = Enumerable.Range(0, 40).Select(i => new Bar(102, 100, i % 20 < 10 ? 100 : 102)).ToArray();
if (Math.Abs(block.Execute(Feed(step))[12] - 129.16666666666666) > 1e-10) throw new Exception("Main step");
block.SignalLine = true;
var trace = block.Execute(Feed(step));
if (trace[13] < 140 || trace[23] > -40) throw new Exception("Clipped signal");
foreach (bool signal in new[] { false, true })
{
    block.SignalLine = signal;
    foreach (int n in new[] { 0, 1, 2, 3, 4, 5, 6, 100 })
    {
        var flat = Feed(Enumerable.Repeat(new Bar(100, 100, 100), n).ToArray());
        if (!block.Execute(flat).SequenceEqual(Enumerable.Repeat(50d, n))) throw new Exception("Flat range");
    }
    if (block.Execute(Feed([new Bar(double.MaxValue, double.MinValue, 0)]))[0] != 50)
        throw new Exception("Wide range");
    var peak = Math.BitIncrement(1d);
    if (block.Execute(Feed([new Bar(peak, 1, peak)]))[0] != 100) throw new Exception("Narrow range");
}
foreach (var (k, s, d) in new[] { (0,3,3), (11,3,3), (5,0,3), (5,11,3), (5,3,0), (5,3,21) })
{
    try { new LagCompensatedStochastic { Kperiod = k, Slowing = s, Dperiod = d }.Execute(feed); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}

Console.WriteLine($"Passed 4000 combinations, {checkedBars} bars. Max error {largestError:R}.");

record struct Bar(double H, double L, double C)
{
    public bool Valid => double.IsFinite(H) && double.IsFinite(L) && double.IsFinite(C) && L <= C && C <= H;
}

public class Prices : DispatchProxy
{
    public double[] H = [], L = [], C = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => H,
        "get_LowPrices" => L,
        "get_ClosePrices" => C,
        _ => throw new NotSupportedException(m?.Name)
    };
}
