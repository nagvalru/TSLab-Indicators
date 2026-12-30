using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
var block = new DoubleStochastic();
if ((block.StochPeriod, block.EmaSmoothPeriod) != (55, 15))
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

// Reference implementation: compute absolute EMA levels with decimal arithmetic,
// then find the highest and lowest level in a separate pass over each full slice.
static double[] Expected(Bar[] bars, int p, int n)
{
    int start = 0;
    var output = new double[bars.Length];
    var average = new decimal[bars.Length];
    decimal result = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        if (!bars[i].Valid)
        {
            output[i] = double.NaN;
            start = i + 1;
            continue;
        }
        int left = Math.Max(start, i - p + 1);
        var candles = bars[left..(i + 1)];
        decimal low = (decimal)candles.Min(bar => bar.L);
        decimal high = (decimal)candles.Max(bar => bar.H);
        decimal k = low == high ? 50 : ((decimal)bars[i].C - low) * 100 / (high - low);
        average[i] = i == start ? k : ((n - 1) * average[i - 1] + 2 * k) / (n + 1);
        var levels = average[left..(i + 1)];
        decimal bottom = levels.Min(), top = levels.Max();
        decimal score = top == bottom ? 50 : (average[i] - bottom) * 100 / (top - bottom);
        result = i == start ? score : ((n - 1) * result + 2 * score) / (n + 1);
        output[i] = (double)result;
    }
    return output;
}

IList<double> Check(Bar[] bars, int p = 55, int n = 15)
{
    var handler = new DoubleStochastic { StochPeriod = p, EmaSmoothPeriod = n };
    var actual = handler.Execute(Feed(bars));
    var wanted = Expected(bars, p, n);
    if (actual.Count != wanted.Length) throw new Exception("Length");
    for (int j = 0; j < wanted.Length; j++)
    {
        if (double.IsNaN(wanted[j]) ? !double.IsNaN(actual[j]) :
            !(actual[j] >= 0 && actual[j] <= 100 && Math.Abs(actual[j] - wanted[j]) < 1e-8))
            throw new Exception($"Bar {j} at ({p},{n}): {actual[j]} vs {wanted[j]}");
        checkedBars++;
    }
    return actual;
}

Check([]);
if (Check([new(5, 3, 5)])[0] != 50) throw new Exception("One bar");
var flat = Enumerable.Repeat(new Bar(8, 8, 8), 105).ToArray();
if (Check(flat).Any(x => x != 50)) throw new Exception("Neutral");
if (Check([..flat, new(12, 8, 12)])[^1] != 56.25) throw new Exception("First break");
Check([new(10, 0, 0), new(100, 0, 100), new(100, 0, 50)], 2, 5);
Check([new(8, 4, 6), new(double.NaN, 1, 2), new(8, 2, 4),
    new(5, double.NegativeInfinity, 4), new(6, 6, 6), new(4, 3, double.NaN),
    new(7, 4, 5), new(5, 6, 5), new(6, 2, 7), new(6, 2, 1), new(6, 2, 3)]);

var random = new Random(242);
var history = Enumerable.Range(0, 237).Select(i =>
{
    double low = random.Next(-200, 201);
    int span = random.Next(51);
    return new Bar(low + span, low, low + random.Next(span + 1));
}).ToArray();
var full = Check(history);
for (int n = 1; n <= 85; n++)
    if (!Check(history[..n]).SequenceEqual(full.Take(n))) throw new Exception("Prefix");
for (int p = 1; p <= 80; p++)
for (int n = 5; n <= 25; n++)
    Check(history, p, n);
if (Check(history, 1).Any(x => x != 50)) throw new Exception("One-bar range");

foreach (var (p, n) in new[] { (0, 15), (81, 15), (55, 4), (55, 26) })
{
    try { new DoubleStochastic { StochPeriod = p, EmaSmoothPeriod = n }.Execute(Feed(history)); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period accepted");
}

// With two available bars, the direction of even a one-ULP move in
// the first average determines whether its position is 0, 50 or 100.
foreach (var (c, expected) in new[] { (1.0, 50.0), (Math.BitIncrement(1.0), 56.25),
                                    (Math.BitDecrement(1.0), 43.75) })
{
    var series = Feed([new(2, 0, 1), new(2, 0, c)]);
    if (block.Execute(series)[1] != expected) throw new Exception("Adjacent closes");
}
block.StochPeriod = 2;
var trend = Enumerable.Repeat(new Bar(2, 0, 2), 12000).ToArray();
trend[0] = new(2, 0, 0);
var rising = block.Execute(Feed(trend));
if (rising.Skip(500).Any(x => !(Math.Abs(x - 100) < 1e-10))) throw new Exception("Saturation");
foreach (double scale in new[] { double.Epsilon, 1, double.MaxValue })
{
    var values = block.Execute(Feed([new(scale, -scale, 0), new(scale, -scale, scale)]));
    if (values[0] != 50 || values[1] != 56.25) throw new Exception("Price scale");
}
if (!new DoubleStochastic().Execute(Feed(history)).SequenceEqual(full)) throw new Exception("State");
Console.WriteLine($"Double Stochastic passed {checkedBars} decimal reference bars, 1680 parameter pairs and boundary tests.");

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
