using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
var block = new DiNapoliStochastic();
if ((block.FastK, block.SlowK, block.SlowD, block.SignalLine) != (8, 3, 3, false))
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

// The reference creates slices explicitly and computes weighted sums in decimal.
static double[] Expected(Bar[] rows, int range, int k, int d, bool signal)
{
    var result = new double[rows.Length];
    int start = 0;
    decimal a = 0, b = 0;
    for (int i = 0; i < rows.Length; i++)
    {
        if (!rows[i].Valid)
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        var part = rows[Math.Max(start, i - range + 1)..(i + 1)];
        decimal hi = (decimal)part.Max(x => x.H), lo = (decimal)part.Min(x => x.L);
        decimal value = hi == lo ? 50 : ((decimal)rows[i].C - lo) * 100 / (hi - lo);
        a = i == start ? value : (value + (k - 1) * a) / k;
        b = i == start ? a : (a + (d - 1) * b) / d;
        result[i] = (double)(signal ? b : a);
    }
    return result;
}

double maxError = 0;
void Check(Bar[] rows, int n, int k, int d, bool signal)
{
    (block.FastK, block.SlowK, block.SlowD, block.SignalLine) = (n, k, d, signal);
    var actual = block.Execute(Feed(rows));
    var reference = Expected(rows, n, k, d, signal);
    if (actual.Count != rows.Length) throw new Exception("Length");
    for (int i = 0; i < actual.Count; i++)
    {
        checkedBars++;
        if (double.IsNaN(actual[i]) && double.IsNaN(reference[i])) continue;
        double error = Math.Abs(actual[i] - reference[i]);
        if (!(error <= 1e-11) || actual[i] < 0 || actual[i] > 100)
            throw new Exception($"Bar {i}, {n}/{k}/{d}, signal {signal}, {actual[i]:R} vs {reference[i]:R}");
        maxError = Math.Max(maxError, error);
    }
}

var random = new Random(249);
var prices = Enumerable.Range(0, 144).Select(i =>
{
    double x = 44000 + random.Next(-70, 71);
    return new Bar(x + random.Next(60), x - random.Next(60), x);
}).ToArray();
prices[31] = new(double.NaN, 0, 0);
prices[32] = new(1, double.NegativeInfinity, 0);
prices[62] = new(3, 5, 4);
prices[91] = new(15, 5, double.PositiveInfinity);
prices[102] = new(7, 0, 8);
for (int n = 1; n <= 30; n++)
for (int k = 1; k <= 10; k++)
for (int d = 1; d <= 10; d++)
foreach (bool signal in new[] { false, true })
    Check(prices, n, k, d, signal);

foreach (bool signal in new[] { false, true })
{
    Check([], 8, 3, 3, signal);
    Check([new(5, 2, 4)], 30, 10, 10, signal);
    var x = Enumerable.Repeat(new Bar(49000, 49000, 49000), 96).ToArray();
    Check(x, 8, 3, 3, signal);
    if (block.Execute(Feed(x)).Any(v => v != 50)) throw new Exception("Flat range");
    x[38] = new(49004, 49000, 49003);
    Check(x, 8, 3, 3, signal);
    var all = block.Execute(Feed(x));
    if (all[38] <= 50 || all[37] != 50) throw new Exception("First change");
    for (int i = 0; i <= x.Length; i++)
        if (!block.Execute(Feed(x[..i])).SequenceEqual(all.Take(i))) throw new Exception("Prefix");
    x[38] = new(49001, 48995, 48996);
    var correction = block.Execute(Feed(x));
    if (!correction.Take(38).SequenceEqual(all.Take(38)) || correction[38] >= 50)
        throw new Exception("Correction");
    (block.FastK, block.SlowK, block.SlowD) = (1, 1, 1);
    var extreme = new Bar[]
    {
        new(double.MaxValue, double.MinValue, 0),
        new(1, Math.BitDecrement(1), 1),
        new(1, 0, double.Epsilon),
        new(1, 0, 0),
        new(1, 0, Math.BitIncrement(0.5)),
        new(1, 0, Math.BitDecrement(0.5))
    };
    var y = block.Execute(Feed(extreme));
    if (y[0] != 50 || y[1] != 100 || y[2] <= 0 || y[3] != 0 || y[4] <= 50 || y[5] >= 50)
        throw new Exception("Precision");
}

foreach (var values in new[] { (0,3,3), (31,3,3), (8,0,3), (8,11,3), (8,3,0), (8,3,11) })
{
    (block.FastK, block.SlowK, block.SlowD) = values;
    try { block.Execute(Feed(prices)); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid parameter accepted");
}
Console.WriteLine($"DiNapoli Stochastic passed {checkedBars} decimal comparisons, maximum difference {maxError:R}.");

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
