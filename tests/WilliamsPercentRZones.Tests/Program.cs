using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}

static ISecurity Feed(Bar[] rows)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var proxy = (Prices)instrument;
    proxy.H = rows.Select(b => b.H).ToArray();
    proxy.L = rows.Select(b => b.L).ToArray();
    proxy.C = rows.Select(b => b.C).ToArray();
    return instrument;
}

static IList<double> Run(Bar[] bars, int p = 14, int n1 = 9, int n2 = 49) =>
    new WilliamsPercentRZones { Period = p, n1 = n1, n2 = n2 }.Execute(Feed(bars));

static double Cell(double c, int a = 9, int b = 49) => Run([new(100, 0, c)], 14, a, b)[0];

var block = new WilliamsPercentRZones();
Require((block.Period, block.n1, block.n2) == (14, 9, 49), "defaults");
Require(Run([]).Count == 0, "empty");
Require(Run([new(4, 4, 4)], 1, 50, 1)[0] == 0, "zero width, inverted thresholds");
Require(Run(Enumerable.Repeat(new Bar(100.3, 100.3, 100.3), 150).ToArray()).All(x => x == 0), "flat");
Require(Cell(100, 1) == 1 && Cell(Math.BitDecrement(100d), 1) == 0, "only exact high");
Require(Cell(30) == 0 && Cell(Math.BitIncrement(30d)) == 0 && Cell(Math.BitDecrement(30d)) == -1, "lower boundary");
Require(Cell(30, 50, 50) == 1 && Cell(Math.BitDecrement(30d), 50, 50) == 0, "upper boundary");
Require(Cell(40, 50, 1) == -1 && Cell(90, 50, 1) == 1, "overlap");
Require(Cell(71) == 0 && Cell(72) == 1, "ceiling before upper test");
Require(Run([new(100, 0, 100), new(30, 30, 30), new(30, 30, 30)], 2).SequenceEqual([1d, 0d, 0d]), "expire high");
Require(Run([new(50, -50, 0)], 1, 26, 25)[0] == 1, "negative low");

for (int k = 1; k <= 7; k++)
{
    int boundary = k * k;
    double at = 100 - 10 * k;
    foreach (var (c, sign) in new[] { (Math.BitDecrement(at), -1), (at, 0), (Math.BitIncrement(at), 1) })
    {
        Require(Cell(c, 1, boundary) == (sign < 0 ? -1 : 0), $"lower {k}");
        Require(Cell(c, boundary + 1, 50) == (sign < 0 ? 0 : 1), $"upper {k}");
    }
}

// This grid has an exact integer numerator and denominator. Exercise every
// parameter pair, including equal and inverted thresholds.
var grid = Enumerable.Range(0, 101).Select(c => new Bar(100, 0, c)).ToArray();
for (int a = 1; a <= 50; a++)
for (int b = 1; b <= 50; b++)
{
    var curve = Run(grid, 1, a, b);
    for (int c = 0; c <= 100; c++)
    {
        int level = ((100 - c) * (100 - c) + 99) / 100;
        Require(curve[c] == (level > b ? -1 : level < a ? 1 : 0), "integer grid");
    }
}

var random = new Random(258);
var bars = Enumerable.Range(0, 1100).Select(i =>
{
    double c = random.Next(-100, 101);
    return new Bar(c + random.Next(7), c - random.Next(8), c);
}).ToArray();
foreach (var p in new[] { 1, 2, 14, 50, 100, 200, 257, 600, int.MaxValue })
{
    var curve = Run(bars, p);
    for (int i = 0; i < bars.Length; i++)
    {
        var window = bars[Math.Max(i + 1 - p, 0)..(i + 1)];
        decimal hi = (decimal)window.Max(b => b.H), lo = (decimal)window.Min(b => b.L);
        decimal d = hi - (decimal)bars[i].C;
        decimal level = hi == lo ? 25 : decimal.Ceiling(100 * d * d / ((hi - lo) * (hi - lo)));
        Require(curve[i] == (level > 49 ? -1 : level < 9 ? 1 : 0), "rolling window");
    }
}
foreach (var invalid in new Bar[] { new(1, 0, 2), new(0, 1, 0), new(double.NaN, 0, 0),
    new(1, double.NegativeInfinity, 0), new(1, 0, double.NaN), new(double.PositiveInfinity, 0, 1) })
{
    var x = Run([.. bars[..30], invalid, .. bars[31..]]);
    Require(double.IsNaN(x[30]) && x.Skip(31).SequenceEqual(Run(bars[31..])), "reset");
}
double e = double.Epsilon, m = double.MaxValue;
Require(Run([new(m, -m, 0)], 1, 26, 25)[0] == 1, "overflow, equal");
Require(Run([new(m, -m, -e)], 1, 26, 25)[0] == -1, "extreme exponents");
Require(Run([new(10 * e, 0, 3 * e)])[0] == 0, "subnormal");
Require(Run([new(10 * e, 0, 2 * e)])[0] == -1, "subnormal below");
foreach (var (p, a, b) in new[] { (0, 9, 49), (-1, 9, 49), (14, 0, 2), (14, 51, 4), (14, 9, 0), (14, 9, 51) })
{
    try { Run([], p, a, b); }
    catch (ArgumentOutOfRangeException) { checks++; continue; }
    throw new Exception("Invalid parameters");
}
Console.WriteLine($"Williams %R Zones passed {checks} checks.");

record struct Bar(double H, double L, double C);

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
