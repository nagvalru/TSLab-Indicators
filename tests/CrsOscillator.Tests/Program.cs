using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, TestSecurity>();
var feed = (TestSecurity)(object)source;
int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
void Compare(IList<double> got, IList<double> expected, string label)
{
    Check(got.Count == expected.Count, label);
    for (int i = 0; i < got.Count; ++i)
    {
        double a = got[i], b = expected[i];
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-8))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double close, double width = 0) =>
    new DataBar(DateTime.Today, close, close + width, close - width, close, 10, 0);

// Independent full window scans. Each typical price is measured from the first
// price in the window, not the current bar. Use the ordinary RSI formula.
static double[] Reference(IDataBar[] bars, CrsOscillator p)
{
    var output = Enumerable.Repeat(double.NaN, bars.Length).ToArray();
    int start = 0, m = p.SignalLine ? p.SlowMA : p.FastMA;
    var mix = new List<double>();
    double alpha = 2.0 / (1 + p.RSIperiod), up = 0, down = 0;
    double wk = 1 - (p.CCIweight + p.RSIweight);
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) || !double.IsFinite(b.Close)
            || b.Close < b.Low || b.Close > b.High)
        {
            start = i + 1;
            mix.Clear();
            up = down = 0;
            continue;
        }
        if (i > start)
        {
            double diff = b.Close - bars[i - 1].Close;
            up = (1 - alpha) * up + alpha * Math.Max(0, diff);
            down = (1 - alpha) * down + alpha * Math.Max(0, -diff);
        }
        int count = i - start + 1;
        if ((wk != 0 && count < p.StochK_period)
            || (p.CCIweight != 0 && count < p.CCIperiod)
            || (p.RSIweight != 0 && count <= p.RSIperiod)) continue;
        double rsi = up == down ? 50 : down == 0 ? 100 : 100 - 100 / (1 + up / down);
        double total = p.RSIweight * (rsi - 50);
        if (wk != 0)
        {
            var window = bars[(i + 1 - p.StochK_period)..(i + 1)];
            double h = window.Max(x => x.High), l = window.Min(x => x.Low);
            total += wk * (h == l ? 0 : (100 * (b.Close - l) / (h - l)) - 50);
        }
        if (p.CCIweight != 0)
        {
            var tp = bars[(i + 1 - p.CCIperiod)..(i + 1)].Select(x => (x.High + x.Low + x.Close) / 3).ToArray();
            double avg = tp.Average(x => x - tp[0]);
            double mad = tp.Average(x => Math.Abs(x - tp[0] - avg));
            if (mad > 0) total += p.CCIweight * (tp[^1] - tp[0] - avg) / (0.015 * mad);
        }
        mix.Add(total);
        if (mix.Count >= m)
        {
            double weighted = 0, weights = 0;
            for (int j = 1; j <= m; ++j)
            {
                weighted += mix[mix.Count - m + j - 1] * j;
                weights += j;
            }
            output[i] = weighted / weights;
        }
    }
    return output;
}
void Test(CrsOscillator p, IDataBar[] bars)
{
    feed.Bars = bars;
    Compare(p.Execute(source), Reference(bars, p), $"CCI={p.CCIperiod}/{p.CCIweight} RSI={p.RSIperiod}/{p.RSIweight} K={p.StochK_period} signal={p.SignalLine}");
}
void Matrix(IDataBar[] bars)
{
    foreach (bool signal in new[] { false, true })
    {
        for (int a = 0; a <= 10; ++a)
            for (int b = 0; b <= 10; ++b)
                Test(new() { CCIweight = a / 10.0, RSIweight = b / 10.0, SignalLine = signal }, bars);
        for (int i = 0; i < 90; ++i)
            Test(new() { CCIperiod = i + 1, RSIperiod = i % 30 + 1, StochK_period = i % 50 + 1,
                FastMA = i % 50 + 1, SlowMA = 50 - i % 50, SignalLine = signal }, bars);
        foreach (var c in new[] { 1, 21, 90 })
        foreach (var k in new[] { 1, 24, 50 })
        foreach (var r in new[] { 1, 21, 30 })
        foreach (var m in new[] { 1, 50 })
            Test(new() { CCIperiod = c, RSIperiod = r, StochK_period = k, FastMA = m, SlowMA = m, SignalLine = signal }, bars);
    }
}

var main = new CrsOscillator();
var signalLine = new CrsOscillator { SignalLine = true };
Check(main.CCIperiod == 21 && main.RSIperiod == 21 && main.StochK_period == 24
    && main.CCIweight == .1 && main.RSIweight == .1 && !main.SignalLine && main.FastMA == 10 && main.SlowMA == 7, "defaults");
foreach (int n in new[] { 0, 1, 6, 7, 10, 23, 24, 29, 30, 32, 33, 100, 1000 })
{
    feed.Bars = Enumerable.Repeat(Bar(12.1), n).ToArray();
    foreach (var p in new[] { main, signalLine })
    {
        int first = p.SignalLine ? 29 : 32;
        var line = p.Execute(source);
        Check(line.Count == n && line.Take(first).All(double.IsNaN) && line.Skip(first).All(x => x == 0), "flat and warm-up");
    }
}
feed.Bars = Enumerable.Repeat(Bar(10), 25).Concat([Bar(12), Bar(11)]).ToArray();
var rsiOnly = new CrsOscillator { CCIweight = 0, RSIweight = 1, RSIperiod = 3, FastMA = 1 };
var balanced = rsiOnly.Execute(source);
Check(balanced[24] == 0 && balanced[25] == 50 && balanced[26] == 0, "equal gains and losses");
feed.Bars = [Bar(10), Bar(11), Bar(12)];
var onlyCci = new CrsOscillator { CCIweight = 1, RSIweight = 0, CCIperiod = 3, FastMA = 1 };
Check(Math.Abs(onlyCci.Execute(source)[2] - 100) < 1e-12, "single-window CCI");
var stochOnly = new CrsOscillator { CCIweight = 0, RSIweight = 0, StochK_period = 2, FastMA = 1 };
feed.Bars = [Bar(10), Bar(11), Bar(11), Bar(8), Bar(8)];
Compare(stochOnly.Execute(source), [double.NaN, 50, 0, -50, 0], "flat after move");

// Values produced by repeated +/- 0.1 clicks at the ends of the panel range.
feed.Bars = [Bar(1), Bar(2), Bar(3)];
var stepped = new CrsOscillator { CCIweight = 0.9999999999999999, RSIweight = 2.7755575615628914e-17,
    CCIperiod = 3, FastMA = 1 };
Compare(stepped.Execute(source), onlyCci.Execute(source), "disabled weights after a panel round trip");
var rng = new Random(147);
var sample = Enumerable.Range(0, 468).Select(i => i switch {
    152 => Bar(double.NaN), 313 => Bar(8,-1), 314 => Bar(4,double.PositiveInfinity),
    < 52 => Bar(10), >= 338 and < 396 => Bar(700),
    _ => Bar(100 + rng.NextDouble() * 45, rng.NextDouble())
}).ToArray();
Matrix(sample);
Test(new() { CCIweight = 0.1234, RSIweight = 0.7654 }, sample);
foreach (var p in new[] { main, signalLine, stochOnly, rsiOnly, onlyCci })
{
    feed.Bars = sample;
    var expected = p.Execute(source);
    for (int n = 0; n <= sample.Length; ++n)
    {
        feed.Bars = sample[..n];
        Compare(p.Execute(source), expected.Take(n).ToArray(), "closed bars");
    }
}
foreach (var invalid in new CrsOscillator[] { new() { CCIperiod=0 }, new() { CCIperiod=91 },
    new() { RSIperiod=0 }, new() { RSIperiod=31 }, new() { StochK_period=0 }, new() { StochK_period=51 },
    new() { FastMA=0 }, new() { SlowMA=51 }, new() { CCIweight=double.NaN }, new() { RSIweight=-.01 },
    new() { CCIweight=1.1 }, new() { RSIweight=double.PositiveInfinity } })
{
    try { invalid.Execute(source); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = data.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTimeOffset.FromUnixTimeSeconds(b.GetProperty("time").GetInt64()).UtcDateTime,
            b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 530 configurations, both lines.");
}
Console.WriteLine($"CrsOscillator passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
