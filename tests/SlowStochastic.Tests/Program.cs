using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
var block = new SlowStochastic();
if ((block.Kperiod, block.D) != (14, false))
    throw new Exception("Defaults");

static ISecurity Feed(Bar[] rows)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var proxy = (Prices)instrument;
    proxy.H = rows.Select(b => b.H).ToArray();
    proxy.L = rows.Select(b => b.L).ToArray();
    proxy.C = rows.Select(b => b.C).ToArray();
    return instrument;
}

// Independent decimal calculation: build the raw series first and average slices.
static double[] Expected(Bar[] bars, int p, bool d)
{
    var raw = new List<decimal>();
    var slow = new List<decimal>();
    var output = new double[bars.Length];
    int start = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        if (!bars[i].Valid)
        {
            raw.Clear();
            slow.Clear();
            start = i + 1;
            output[i] = double.NaN;
            continue;
        }
        var range = bars[Math.Max(start, i - p + 1)..(i + 1)];
        decimal low = (decimal)range.Min(b => b.L), high = (decimal)range.Max(b => b.H);
        raw.Add(high == low ? 50 : ((decimal)bars[i].C - low) * 100 / (high - low));
        slow.Add(raw.TakeLast(3).Average());
        output[i] = (double)(d ? slow.TakeLast(3).Average() : slow.Last());
    }
    return output;
}

IList<double> Check(Bar[] bars, int p = 14, bool d = false)
{
    var actual = new SlowStochastic { Kperiod = p, D = d }.Execute(Feed(bars));
    var expected = Expected(bars, p, d);
    if (actual.Count != expected.Length) throw new Exception("Length");
    for (int j = 0; j < expected.Length; j++)
    {
        if (double.IsNaN(expected[j]) ? !double.IsNaN(actual[j]) :
            !(actual[j] >= 0 && actual[j] <= 100 && Math.Abs(actual[j] - expected[j]) < 1e-10))
            throw new Exception($"Bar {j} at ({p},{d}): {actual[j]} vs {expected[j]}");
        checkedBars++;
    }
    return actual;
}

var random = new Random(244);
var history = Enumerable.Range(0, 1440).Select(j =>
{
    double x = random.Next(-3000, 3000) / 10.0;
    return new Bar(x + random.Next(0, 10), x - random.Next(0, 10), x);
}).ToArray();
Bar[] sample = [new(10, 0, 0), new(10, 0, 10), new(10, 0, 5), new(10, 0, 0)];
if (!Check(sample).SequenceEqual(new double[] { 0, 50, 50, 50 }) ||
    !Check(sample, 14, true).SequenceEqual(new double[] { 0, 25, 100.0 / 3, 50 }))
    throw new Exception("Initial averages");

foreach (bool signal in new[] { false, true })
{
    block.D = signal;
    Check([], d: signal);
    Check([new(5, 3, 5)], d: signal);
    var flat = Enumerable.Repeat(new Bar(8, 8, 8), 105).ToArray();
    if (Check(flat, d: signal).Any(x => x != 50)) throw new Exception("Flat range");
    Check([..flat, new(12, 8, 12), ..flat], d: signal);
    Check([new(8, 4, 6), new(double.NaN, 1, 2), new(8, 2, 4),
        new(5, double.NegativeInfinity, 4), new(6, 6, 6), new(4, 3, double.NaN),
        new(7, 4, 5), new(5, 6, 5), new(6, 2, 7), new(6, 2, 1), new(6, 2, 3)], d: signal);
    var full = Check(history, d: signal);
    for (int j = 1; j <= 56; j++)
        if (!Check(history[..j], d: signal).SequenceEqual(full.Take(j))) throw new Exception("Prefix");
    for (int p = 1; p <= 20; p++) Check(history, p, signal);
    foreach (double scale in new[] { double.Epsilon, 1, double.MaxValue })
    {
        var values = block.Execute(Feed([new(scale, -scale, 0), new(scale, -scale, scale)]));
        if (values[0] != 50 || values[1] != (signal ? 62.5 : 75)) throw new Exception("Scale");
    }
    if (!block.Execute(Feed(history)).SequenceEqual(full)) throw new Exception("State");
}

foreach (int p in new[] { -1, 0, 21, int.MaxValue })
{
    try { new SlowStochastic { Kperiod = p }.Execute(Feed(history)); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}

Console.WriteLine($"Slow Stochastic passed {checkedBars} decimal reference bars, 40 parameter pairs and boundary tests.");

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
