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

// Direct decimal sums of buying pressure and true range over each window.
static double[] Reference(Bar[] rows, int[] p, int[] w)
{
    var expected = new double[rows.Length];
    int valid = 0;
    for (int i = 0; i < rows.Length; i++)
    {
        valid = rows[i].Valid ? valid + 1 : 0;
        if (valid <= p.Max())
        {
            expected[i] = double.NaN;
            continue;
        }
        decimal weighted = 0;
        for (int j = 0; j < 3; j++)
        {
            decimal bp = 0, tr = 0;
            for (int t = i - p[j] + 1; t <= i; t++)
            {
                var bar = rows[t];
                decimal h = (decimal)bar.H, l = (decimal)bar.L, prev = (decimal)rows[t - 1].C;
                bp += (decimal)bar.C - Math.Min(prev, l);
                tr += Math.Max(h - l, Math.Max(Math.Abs(prev - h), Math.Abs(prev - l)));
            }
            weighted += w[j] * (tr == 0 ? 0.5m : bp / tr);
        }
        expected[i] = (double)(100 * weighted / w.Sum());
    }
    return expected;
}

static UltimateOscillator Create(int[] p, int[] w) => new()
{
    FastPeriod = p[0], MiddlePeriod = p[1], SlowPeriod = p[2],
    FastK = w[0], MiddleK = w[1], SlowK = w[2]
};

var block = new UltimateOscillator();
int[] defaults = [7, 14, 28, 4, 2, 1];
if (!defaults.SequenceEqual(new[] { block.FastPeriod, block.MiddlePeriod, block.SlowPeriod,
        block.FastK, block.MiddleK, block.SlowK })) throw new Exception("Defaults");

var rng = new Random(253);
var bars = Enumerable.Range(0, 330).Select(i =>
{
    double c = rng.Next(-180, 160);
    return new Bar(c + rng.Next(8), c - rng.Next(8), c);
}).ToArray();
bars[104] = new Bar(double.NaN, 1, 2);
bars[105] = new Bar(3, double.NegativeInfinity, 2);
bars[106] = new Bar(3, 1, double.NaN);
bars[210] = new Bar(4, 2, 5);
Array.Fill(bars, new Bar(2, 2, 2), 211, 52);
var feed = Feed(bars);
double largestError = 0;
int cases = 0;
void Test(int[] config)
{
    var p = config[..3];
    var w = config[3..];
    var test = Create(p, w);
    var expected = Reference(bars, p, w);
    var actual = test.Execute(feed);
    cases++;
    if (actual.Count != expected.Length) throw new Exception("Length");
    for (int i = 0; i < actual.Count; i++)
    {
        checkedBars++;
        if (double.IsNaN(actual[i]) && double.IsNaN(expected[i])) continue;
        double error = Math.Abs(actual[i] - expected[i]);
        if (!(error < 1e-10 && actual[i] >= 0 && actual[i] <= 100))
            throw new Exception($"{cases} at {i}: {actual[i]} vs {expected[i]}");
        largestError = Math.Max(error, largestError);
    }
    if (!test.Execute(Feed(bars[..186])).SequenceEqual(actual.Take(186))) throw new Exception("Prefix");
    if (!test.Execute(Feed(bars[107..])).SequenceEqual(actual.Skip(107))) throw new Exception("Gap");
}

for (int j = 0; j < 6; j++)
{
    int max = j < 3 ? 100 : 20;
    var cfg = defaults.ToArray();
    for (int n = 1; n <= max; n++)
    {
        cfg[j] = n;
        Test(cfg);
    }
    foreach (int n in new[] { 0, max + 1 })
    {
        cfg[j] = n;
        try { Create(cfg[..3], cfg[3..]).Execute(feed); }
        catch (ArgumentOutOfRangeException) { continue; }
        throw new Exception("Invalid setting accepted");
    }
}
for (int mask = 0; mask < 64; mask++)
    Test(Enumerable.Range(0, 6).Select(i => (mask & (1 << i)) == 0 ? 1 : i < 3 ? 100 : 20).ToArray());
Test([28, 7, 14, 1, 4, 2]);

foreach (int n in new[] { 0, 1, 7, 14, 27, 28, 29, 100 })
{
    var flat = block.Execute(Feed(Enumerable.Repeat(new Bar(100, 100, 100), n).ToArray()));
    if (flat.Count != n || !flat.Take(28).All(double.IsNaN) || flat.Skip(28).Any(x => x != 50))
        throw new Exception("Neutral range or warm-up");
}

var single = Create([1, 1, 1], [1, 2, 3]);
if (single.Execute(Feed([new(10, 10, 10), new(16, 14, 15)]))[1] != 100 * (5d / 6))
    throw new Exception("Gap up");
if (single.Execute(Feed([new(16, 16, 16), new(12, 8, 10)]))[1] != 25)
    throw new Exception("Gap down");
if (single.Execute(Feed([new(0, 0, 0), new(double.MaxValue, double.MinValue, 0)]))[1] != 50)
    throw new Exception("Overflow");
if (single.Execute(Feed([new(0, 0, 0), new(double.Epsilon, 0, double.Epsilon)]))[1] != 100)
    throw new Exception("Subnormal range");
var spike = Enumerable.Repeat(new Bar(2, 0, 1), 32).ToArray();
spike[29] = new Bar(101, 0, 101);
var two = Create([2, 2, 2], [4, 2, 1]);
var after = two.Execute(Feed(spike));
if (Math.Abs(after[31] - 100 * 2d / 103) > 1e-10)
    throw new Exception("Use the sum of true ranges, including the previous close");

Console.WriteLine($"Passed {cases} combinations, {checkedBars} bars. Max error {largestError:R}.");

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
