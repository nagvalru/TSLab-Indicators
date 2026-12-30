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

static IList<double> Run(Bar[] bars, int p = 14, int pre = 0, int post = 0, int phase = 0) =>
    new WilliamsPercentR { WPRPeriod = p, preSmooth = pre, postSmooth = post, postSmoothPhase = phase }
        .Execute(Feed(bars));

void Compare(IList<double> got, IList<double> expected, string label)
{
    Require(got.Count == expected.Count, label);
    for (int i = 0; i < got.Count; ++i)
    {
        if (!got[i].Equals(expected[i]) && !(Math.Abs(got[i] - expected[i]) < 1e-9))
            throw new InvalidOperationException($"{label} bar {i + 1}: {got[i]:R} vs {expected[i]:R}");
        checks++;
    }
}

// Rebuild every range from individual bars, using the public JMA separately
// for the close and the oscillator. No rolling queues in the reference.
static IList<double> Reference(Bar[] rows, int p, int pre, int post, int phase)
{
    IList<double> c = rows.Select(b => b.C).ToArray();
    if (pre > 0) c = new JMA { Length = pre, Phase = 100 }.Execute(c);
    var raw = new double[rows.Length];
    for (int i = 0; i < rows.Length; i++)
    {
        var window = rows[Math.Max(0, i - p + 1)..(i + 1)];
        double h = window.Max(b => b.H);
        double l = window.Min(b => b.L);
        raw[i] = h == l ? -50 : -100 * ((h - c[i]) / (h - l));
    }
    return post == 0 ? raw : new JMA { Length = post, Phase = phase }.Execute(raw);
}

var defaults = new WilliamsPercentR();
Require((defaults.WPRPeriod, defaults.preSmooth, defaults.postSmooth, defaults.postSmoothPhase)
    == (14, 0, 0, 0), "defaults");
var sample = new Bar[] { new(20, 10, 10), new(17, 15, 15), new(19, 14, 19), new(18, 12, 12) };
Compare(Run(sample, 3), [-100, -50, -10, -100], "available bars and expiry");
Compare(Run([new(2, 2, 2), new(2, 2, 2), new(3, 2, 3)]), [-50, -50, 0], "flat then high");
Compare(Run([new(double.MaxValue, -double.MaxValue, 0)]), [-50], "wide range");
Require(Run([new(200, 100, Math.BitDecrement(150d))])[0] < -50 &&
        Run([new(200, 100, Math.BitIncrement(150d))])[0] > -50, "midpoint neighbours");

var bars = Enumerable.Range(0, 388).Select(i =>
{
    double centre = 50000 + ((i * 13 + i / 5) % 31) / 4.0;
    return new Bar(centre + 2.5, centre - 1.5, centre + (i % 5 - 2) * 0.5);
}).ToArray();
for (int p = 3; p <= 50; p++)
{
    var got = Run(bars, p);
    for (int i = 0; i < bars.Length; i++)
    {
        var window = bars[Math.Max(0, i - p + 1)..(i + 1)];
        decimal hi = (decimal)window.Max(b => b.H);
        decimal lo = (decimal)window.Min(b => b.L);
        double value = (double)(100m * ((decimal)bars[i].C - hi) / (hi - lo));
        Require(Math.Abs(got[i] - value) < 1e-12 && got[i] is >= -100 and <= 0, "decimal %R");
    }
}
foreach (var (pre, post) in new[] { (0,0), (0,1), (2,0), (0,3), (3,0), (14,14), (3,50), (50,3), (50,50) })
foreach (int phase in Enumerable.Range(-4, 9).Select(i => i * 25))
{
    var line = Run(bars, 14, pre, post, phase);
    Compare(line, Reference(bars, 14, pre, post, phase), $"JMA {pre}/{post}/{phase}");
    foreach (int length in new[] { 0, 1, 2, 3, 13, 14, 49, 50, 63, 64, 74, 75, 110, 111, 240 })
        Require(Run(bars[..length], 14, pre, post, phase).SequenceEqual(line.Take(length)), "short prefix");
}
foreach (var bad in new Bar[] { new(4, 2, double.NaN), new(double.PositiveInfinity, 0, 0),
    new(1, double.NaN, 0), new(0, 1, 0), new(1, 0, 2) })
{
    var broken = bars.ToArray();
    broken[177] = bad;
    var reset = Run(broken, 50, 14, 3, -75);
    Require(double.IsNaN(reset[177]), "gap");
    Require(reset.Take(177).SequenceEqual(Run(bars[..177], 50, 14, 3, -75)), "before gap");
    Require(reset.Skip(178).SequenceEqual(Run(bars[178..], 50, 14, 3, -75)), "restart");
}

var step = Enumerable.Range(0, 190).Select(i => i < 120 ? 100d + i % 3 : 110d)
    .Select(c => new Bar(c,c,c)).ToArray();
var lag = Run(step, 14, 50);
Require(lag[132] > 0 && lag.Skip(133).All(x => x == -50), "no division by epsilon");
Require(Run(Enumerable.Repeat(new Bar(100.3,100.3,100.3), 500).ToArray(), 50, 50, 50, 100)
    .All(x => x == -50), "constant");
Require(Run(bars, 14, 3, 0, -100).SequenceEqual(Run(bars, 14, 3, 0, 100)), "inactive phase");
Require(!Run(bars, 14, 0, 3, -25).SequenceEqual(Run(bars, 14, 0, 3, 25)), "phase affects %R");
foreach (var (p,pre,post,phase) in new[] { (2,0,0,0), (51,0,0,0), (14,-1,0,0), (14,51,0,0),
    (14,0,-1,0), (14,0,51,0), (14,0,0,-101), (14,0,1,101) })
{
    try { Run([], p, pre, post, phase); }
    catch (ArgumentOutOfRangeException) { checks++; continue; }
    throw new Exception("Invalid parameters");
}
Console.WriteLine($"Williams %R passed {checks} checks.");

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
