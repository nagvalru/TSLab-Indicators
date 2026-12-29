using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new VininI_WPR_FO();
if (block.WPR_Period != 5 || block.MA_Period != 9) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
var start = new DateTime(2026, 12, 10);
IDataBar Bar(double h, double l, double c) => new DataBar(start, c, h, l, c, 1, 0);
IList<double> Run(IDataBar[] bars, int n = 5, int m = 9)
{
    feed.Bars = bars;
    block.WPR_Period = n;
    block.MA_Period = m;
    return block.Execute(security);
}

void Equal(double actual, double expected, string id)
{
    if (!actual.Equals(expected) &&
        (!double.IsFinite(actual) || !double.IsFinite(expected) || Math.Abs(actual - expected) > 2e-12))
        throw new Exception($"{id}: {actual:R} vs {expected:R}");
    checks++;
}

// Independent full-window scan and a weighted sum rather than an EMA update.
void Check(IDataBar[] bars, int n = 5, int m = 9, bool prefixes = false)
{
    var y = Run(bars, n, m);
    if (y.Count != bars.Length) throw new Exception("Length");
    double avg = double.NaN;
    for (int i = 0; i < bars.Length; ++i)
    {
        double h = double.NegativeInfinity, l = double.PositiveInfinity;
        var bar = bars[i];
        double c = bar.Close;
        bool valid = i >= n - 1 && double.IsFinite(c) && c >= bar.Low && c <= bar.High;
        for (int j = i - n + 1; valid && j <= i; j++)
        {
            var b = bars[j];
            valid = double.IsFinite(b.High) && double.IsFinite(b.Low) && b.High >= b.Low;
            h = Math.Max(h, b.High);
            l = Math.Min(l, b.Low);
        }
        if (valid)
        {
            double r = h == l ? -50 : -100 * ((h - c) / (h - l));
            double x = (r + 50) / 10;
            avg = double.IsNaN(avg) ? x : (avg * (m - 1) + 2 * x) / (m + 1);
        }
        else avg = double.NaN;
        double expected = (Math.Exp(2 * avg) - 1) / (Math.Exp(2 * avg) + 1);
        Equal(y[i], expected, $"WPR {n}, EMA {m}, bar {i}");
        if (prefixes && !Run(bars[..(i + 1)], n, m)[i].Equals(y[i]))
            throw new Exception($"Prefix {i}");
    }
}

foreach (var (n, m) in new[] { (2, 9), (26, 9), (5, 2), (5, 51) })
{
    try { Run([], n, m); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
var flat = Enumerable.Repeat(Bar(100, 100, 100), 80).ToArray();
for (int len = 0; len <= 26; len++) Check(flat[..len], prefixes: true);
var stop = Enumerable.Range(0, 200).Select(i => {
    double v = Math.Max(75, 100 - i);
    return Bar(v, v, v);
}).ToArray();
Check(stop, prefixes: true);
var stopped = Run(stop);
if (stopped.Skip(4).Any(x => !(x < 0)) || stopped[32] <= stopped[28])
    throw new Exception("Flat range after decline");
foreach (var c in new[] { 99.0, 100.0, 101.0 })
    Check(Enumerable.Repeat(Bar(101, 99, c), 48).ToArray());
var sample = Enumerable.Range(0, 213).Select(i => {
    double c = 100 + 11 * Math.Sin(.11 * i) + i % 4;
    return Bar(c + i % 5, c - i % 7, c);
}).ToArray();
var gaps = sample.ToArray();
gaps[26] = Bar(5, 3, double.NaN);
gaps[51] = Bar(double.NaN, 5, 7);
gaps[85] = Bar(7, double.NegativeInfinity, 4);
gaps[118] = Bar(3, 5, 4);
gaps[147] = Bar(1, 0, 2);
gaps[150] = Bar(0, -1, double.PositiveInfinity);
gaps[157] = Bar(1e-14, -1e-14, 0);
foreach (int n in new[] { 3, 5, 25 })
foreach (int m in new[] { 3, 9, 50 })
{
    Check(gaps, n, m, true);
    Check(Enumerable.Range(0, 143).Select(i => i == 30 ? Bar(20, 20, 20) : Bar(0, 0, 0)).ToArray(), n, m);
}
foreach (double scale in new[] { double.Epsilon, double.MaxValue, 1.0 })
foreach (double factor in new[] { -1.0, 0, 1.0 })
{
    var x = Enumerable.Repeat(Bar(scale, -scale, scale * factor), 31).ToArray();
    Equal(Run(x)[^1], Math.Tanh(5 * factor), "Extreme prices");
}
double a = 1e305, b = Math.BitIncrement(a), d = Math.BitIncrement(b);
Equal(Run(Enumerable.Repeat(Bar(d, a, b), 5).ToArray())[^1], 0, "Narrow range");
IDataBar[]? real = null;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    real = data.RootElement.GetProperty("Src").EnumerateArray().Select(p =>
        Bar(p.GetProperty("high").GetDouble(), p.GetProperty("low").GetDouble(),
            p.GetProperty("close").GetDouble())).ToArray();
    if (real.Length < 100) throw new Exception("Insufficient data");
}
for (int n = 3; n <= 25; ++n)
for (int m = 3; m <= 50; ++m)
{
    Check(sample, n, m);
    if (real != null) Check(real, n, m);
}
Console.WriteLine($"VininI_WPR_FO passed {checks} values, real bars {real?.Length ?? 0}.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
