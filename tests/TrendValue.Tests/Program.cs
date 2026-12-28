using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var model = new TrendValue();
if ((model.atrPeriod, model.Period, model.atrSensitivity, model.shiftPercent) != (10, 13, 1.5, 0.0)) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IList<double> Run(Bar[] rows, int a = 10, int n = 13, double k = 1.5, double p = 0)
{
    feed.High = Array.ConvertAll(rows, r => r.High);
    feed.Low = Array.ConvertAll(rows, r => r.Low);
    feed.Close = Array.ConvertAll(rows, r => r.Close);
    (model.atrPeriod, model.Period, model.atrSensitivity, model.shiftPercent) = (a, n, k, p);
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

// Independent reference: rescan each window newest first. Compute all
// raw bands before applying the trailing rule and selecting the output.
void Verify(Bar[] bars, bool exhaustive)
{
    var quotes = Array.ConvertAll(bars, b => (H: (decimal)b.High, L: (decimal)b.Low, C: (decimal)b.Close));
    var tr = new decimal[bars.Length];
    for (int i = 0; i < tr.Length; i++)
    {
        var b = quotes[i];
        tr[i] = i == 0 ? b.H - b.L : Math.Max(b.H - b.L,
            Math.Max(Math.Abs(b.H - quotes[i-1].C), Math.Abs(b.L - quotes[i-1].C)));
    }
    foreach (int n in exhaustive ? Enumerable.Range(5, 36) : new[] { 5, 13, 40 })
    {
        var high = new decimal[bars.Length];
        var low = new decimal[bars.Length];
        for (int i = 0; i < bars.Length; ++i)
        {
            int m = Math.Min(i + 1, n), total = 0;
            for (int j = 0; j < m; ++j)
            {
                high[i] += (m - j) * quotes[i - j].H;
                low[i] += (m - j) * quotes[i - j].L;
                total += m - j;
            }
            high[i] /= total;
            low[i] /= total;
        }
        foreach (int a in exhaustive ? Enumerable.Range(1, 30) : new[] { 1, 10, 30 })
        {
            decimal k = (a, n) == (10, 13) ? 1.5m : (1 + (a + 11 * n) % 30) / 10m;
            decimal p = (a, n) == (10, 13) ? 0 : (a * 17 + 3 * n) % 51 / 10m;
            var line = Run(bars, a, n, (double)k, (double)p);
            decimal atr = 0;
            var up = new decimal[bars.Length];
            var down = new decimal[bars.Length];
            for (int i = 0; i < bars.Length; ++i)
            {
                atr = i < a ? tr.Take(i+1).Average() : (atr * (a-1) + tr[i]) / a;
                up[i] = high[i] + high[i] * p / 100 + k * k * atr;
                down[i] = low[i] - low[i] * p / 100 - k * k * atr;
            }
            int side = 1;
            for (int i = 0; i < bars.Length; ++i)
            {
                if (i > 0)
                {
                    if (quotes[i].C < down[i - 1]) side = -1;
                    else if (quotes[i].C > up[i - 1]) side = 1;
                    if (side > 0 && down[i] < down[i - 1]) down[i] = down[i - 1];
                    if (side < 0 && up[i] > up[i - 1]) up[i] = up[i - 1];
                }
                Check(line[i], (double)(side == 1 ? down[i] : up[i]), 1e-9);
            }
        }
    }
}

Check(Run([]).Count, 0);
Check(Run([new Bar(15, 5, 8)])[0], -17.5);
for (int len = 1; len <= 41; ++len)
    foreach (double x in new[] { 0, 0.1, 50.3, -45.7, 50102.1 })
        foreach (var value in Run(Enumerable.Repeat(Flat(x), len).ToArray())) Check(value, x);
Check(Run([Flat(100)], 1, 5, 3, 5)[0], 95);
Check(Run([Flat(100), Flat(99.9)], 1, 5, 1, 0.1)[1], 99.9);
Check(Run([Flat(100), Flat(99.9)], 1, 5, 1, 0.10000000000000009)[1], 99.9);
Check(Run([Flat(100), Flat(99.89)], 1, 5, 1, 0.1)[1], 100.1);
// After a switch the previous inactive band still limits the new value.
Check(Run([Flat(100), Flat(95)], 1, 5, 1, 5)[1], 95);
var reverse = Run([Flat(100), Flat(94), Flat(105), Flat(105.01)], 1, 5, 1, 5);
Check(reverse[1], 105);
Check(reverse[2], 105);
if (reverse[3] >= 100) throw new Exception("Strict cross above the previous upper band");
var jumped = Enumerable.Range(0, 320).Select(i => Flat(i < 50 ? 40.3 : 50.3)).ToArray();
Verify(jumped, false);
var rng = new Random(196);
var mixed = Enumerable.Range(0, 325).Select(i =>
{
    double x = rng.Next(800, 1150) / 10d;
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
Console.WriteLine($"TrendValue: {checks} checks passed.");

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
