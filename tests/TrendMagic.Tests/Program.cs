using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var model = new TrendMagic();
if ((model.PeriodATR, model.PeriodCCI) != (5, 50)) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IList<double> Run(Bar[] rows, int a = 5, int n = 50)
{
    feed.High = Array.ConvertAll(rows, r => r.High);
    feed.Low = Array.ConvertAll(rows, r => r.Low);
    feed.Close = Array.ConvertAll(rows, r => r.Close);
    (model.PeriodATR, model.PeriodCCI) = (a, n);
    var result = model.Execute(security);
    if (result.Count != rows.Length) throw new Exception("Length");
    ++checks;
    return result;
}
void Check(double value, double expected, double tolerance = 0)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > tolerance))
        throw new Exception($"Got {value:R}, expected {expected:R}");
    ++checks;
}

Bar Flat(double x) => new(x, x, x);

// Rescan decimal quotes without a rolling sum. Use the actual CCI
// denominator, and Wilder's weighted numerator rather than the delta form.
void Verify(Bar[] bars, bool exhaustive)
{
    var quotes = Array.ConvertAll(bars, b => (H: (decimal)b.High, L: (decimal)b.Low, C: (decimal)b.Close));
    var p = Array.ConvertAll(quotes, b => b.H + b.L + b.C);
    var tr = new decimal[bars.Length];
    for (int i = 0; i < tr.Length; i++)
    {
        var b = quotes[i];
        tr[i] = i == 0 ? b.H - b.L : Math.Max(b.H - b.L,
            Math.Max(Math.Abs(b.H - quotes[i-1].C), Math.Abs(b.L - quotes[i-1].C)));
    }
    foreach (int n in exhaustive ? Enumerable.Range(5, 96) : new[] { 5, 50, 100 })
    {
        var up = new bool[p.Length];
        for (int i = 0; i < p.Length; i++)
        {
            int k = Math.Min(i + 1, n);
            decimal sum = 0, deviation = 0;
            for (int j = i + 1 - k; j <= i; ++j) sum += p[j];
            for (int j = i + 1 - k; j <= i; ++j) deviation += Math.Abs(k * p[j] - sum);
            decimal cci = deviation == 0 ? 0 : (k * p[i] - sum) * k / (0.015m * deviation);
            up[i] = cci >= 0;
        }
        foreach (int a in exhaustive ? Enumerable.Range(1, 30) : new[] { 1, 5, 30 })
        {
            var line = Run(bars, a, n);
            decimal level = 0, range = 0;
            for (int i = 0; i < p.Length; i++)
            {
                range = i < a ? tr.Take(i+1).Average() : (range * (a-1) + tr[i]) / a;
                level = i == 0 ? (quotes[i].H + quotes[i].L) / 2
                    : up[i] ? Math.Max(level, quotes[i].L - range)
                            : Math.Min(level, quotes[i].H + range);
                Check(line[i], (double)level, 1e-9);
            }
        }
    }
}

Check(Run([]).Count, 0);
Check(Run([new Bar(15, 5, 8)])[0], 10);
Check(Run([new Bar(15, 5, 15), Flat(40)], 1)[1], 15);
Check(Run([Flat(3), Flat(3), Flat(6)], 1)[2], 3);
var jump = Enumerable.Range(0, 320).Select(i => Flat(i < 50 ? 40.3 : 50.3)).ToArray();
Check(Run(jump, 5, 5)[54], 49.4808, 1e-12);
Verify(jump, false);
foreach (double x in new[] { 0, 0.1, 50.3, -45.7, 50102.1, double.MaxValue, double.Epsilon })
    foreach (var value in Run(Enumerable.Repeat(Flat(x), 203).ToArray())) Check(value, x);

// A level below the flat price can rise only when CCI is nonnegative.
Bar[] tie = [Flat(0), Flat(0), Flat(0), Flat(0), Flat(0), Flat(10), Flat(10), Flat(10), Flat(10), Flat(10)];
var flat = Run(tie, 5, 5);
if (!(flat[9] > flat[8])) throw new Exception("CCI zero");
tie[9] = Flat(Math.BitDecrement(10));
Check(Run(tie, 5, 5)[9], flat[8]);
tie[9] = Flat(Math.BitIncrement(10));
Check(Run(tie, 5, 5)[9], flat[9], 1e-12);
var enormous = Run([Flat(double.MaxValue), Flat(-double.MaxValue), Flat(0), Flat(2)], 1);
if (enormous.Any(x => !double.IsFinite(x))) throw new Exception("Finite input");

var rng = new Random(195);
var mixed = Enumerable.Range(0, 325).Select(i =>
{
    double x = rng.Next(-250, 340) / 10d;
    return new Bar(x + rng.Next(8), x - rng.Next(8), x);
}).ToArray();
Verify(mixed, true);
var full = Run(mixed);
for (int k = 1; k < mixed.Length; ++k)
{
    var prefix = Run(mixed[..k]);
    for (int i = 0; i < k; ++i) Check(prefix[i], full[i]);
}
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    foreach (var gap in new[] { new Bar(bad, 4, 5), new Bar(6, bad, 5), new Bar(6, 4, bad) })
    {
        var interrupted = Run([.. mixed, gap, .. mixed]);
        Check(interrupted[mixed.Length], double.NaN);
        for (int i = 0; i < full.Count; ++i) Check(interrupted[i + mixed.Length + 1], full[i]);
    }
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(b => new Bar(
        b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(),
        b.GetProperty("close").GetDouble())).ToArray(), true);
}
Console.WriteLine($"TrendMagic: {checks} checks passed.");

readonly record struct Bar(double High, double Low, double Close);
public class Feed : DispatchProxy
{
    public double[] High = [], Low = [], Close = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => High,
        "get_LowPrices" => Low, "get_ClosePrices" => Close,
        _ => throw new NotSupportedException(m?.Name)
    };
}
