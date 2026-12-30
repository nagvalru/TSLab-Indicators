using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
var block = new DoubleSmoothedStochastic();
if ((block.Period, block.Period2, block.Period1) != (5, 20, 10))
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

// Reference: recompute each range from a slice, then run four independent decimal
// passes. Keep the ratio of the two smoothed series, not the EMA of a percentage.
static decimal[] Exponential(decimal[] values, int n)
{
    decimal previous = values[0];
    return values.Select(v => previous = (2 * v + (n - 1) * previous) / (n + 1)).ToArray();
}

static IEnumerable<double> Expected(Bar[] bars, int p, int a, int b)
{
    int start = 0;
    while (start < bars.Length)
    {
        int end = start;
        while (end < bars.Length && bars[end].Valid) end++;
        if (end > start)
        {
            var distances = new decimal[end - start];
            var ranges = new decimal[end - start];
            for (int i = start; i < end; i++)
            {
                var window = bars[Math.Max(start, i + 1 - p)..(i + 1)];
                decimal low = (decimal)window.Min(bar => bar.L);
                distances[i - start] = (decimal)bars[i].C - low;
                ranges[i - start] = (decimal)window.Max(bar => bar.H) - low;
            }
            var top = Exponential(Exponential(distances, a), b);
            var bottom = Exponential(Exponential(ranges, a), b);
            for (int j = 0; j < top.Length; j++)
                yield return bottom[j] == 0 ? 50 : (double)(100 * top[j] / bottom[j]);
        }
        if (end < bars.Length) yield return double.NaN;
        start = end + 1;
    }
}

IList<double> Check(Bar[] bars, int period = 5, int first = 20, int second = 10)
{
    var handler = new DoubleSmoothedStochastic { Period = period, Period2 = first, Period1 = second };
    var instrument = Feed(bars);
    var actual = handler.Execute(instrument);
    var wanted = Expected(bars, period, first, second).ToArray();
    if (actual.Count != wanted.Length) throw new Exception("Length");
    for (int j = 0; j < wanted.Length; j++)
    {
        if (double.IsNaN(wanted[j]) ? !double.IsNaN(actual[j]) :
            !(actual[j] >= 0 && actual[j] <= 100 && Math.Abs(actual[j] - wanted[j]) < 2e-10))
            throw new Exception($"Bar {j} at ({period},{first},{second}): {actual[j]} vs {wanted[j]}");
        checkedBars++;
    }
    return actual;
}

Check([]);
Check([new(5, 3, 5)]);
var flat = Enumerable.Repeat(new Bar(8, 8, 8), 96).ToArray();
if (Check(flat).Any(x => x != 50)) throw new Exception("Neutral");
Check([..flat, new(12, 8, 12), new(14, 8, 8)]);
Check([new(10, 0, 0), new(100, 0, 100)], 1, 5, 5);
Check([new(8, 4, 6), new(double.NaN, 1, 2), new(8, 2, 4),
    new(5, double.NegativeInfinity, 4), new(6, 6, 6), new(4, 3, double.NaN),
    new(7, 4, 5), new(5, 6, 5), new(6, 2, 7), new(6, 2, 1), new(6, 2, 3)]);

var random = new Random(241);
var history = Enumerable.Range(0, 502).Select(i =>
{
    double low = random.Next(-200, 201);
    int span = random.Next(51);
    return new Bar(low + span, low, low + random.Next(span + 1));
}).ToArray();
var full = Check(history);
for (int n = 1; n <= 50; n++)
    if (!Check(history[..n]).SequenceEqual(full.Take(n))) throw new Exception("Prefix");
for (int p = 1; p <= 20; p++)
{
    Check(history, p, 5 * p, 105 - 5 * p);
    foreach (int a in new[] {5, 20, 100})
    foreach (int b in new[] {5, 10, 100})
        Check(history, p, a, b);
}
foreach (int p in new[] {0, 21})
    Reject(p, 20, 10);
foreach (int n in new[] {4, 101})
{
    Reject(5, n, 10);
    Reject(5, 20, n);
}
void Reject(int p, int a, int b)
{
    try { new DoubleSmoothedStochastic { Period = p, Period2 = a, Period1 = b }.Execute(Feed(history)); }
    catch (ArgumentOutOfRangeException) { return; }
    throw new Exception("Invalid period accepted");
}

block.Period = 1;
block.Period1 = block.Period2 = 5;
var tiny = double.Epsilon;
var huge = double.MaxValue;
foreach (Bar first in new Bar[] { new(4, 0, 1), new(4 * tiny, 0, tiny), new(huge, -huge, -huge / 2) })
{
    var bars = new Bar[15000];
    bars[0] = first;
    bars[^1] = new(1, 0, 1);
    var actual = block.Execute(Feed(bars));
    if (actual.Take(bars.Length - 1).Any(x => !(Math.Abs(x - 25) < 1e-8)) || actual[^1] != 100)
        throw new Exception("Range decay or scaling error");
}
Console.WriteLine($"Double Smoothed Stochastic passed {checkedBars} reference bars and three 15000-bar scale tests.");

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
