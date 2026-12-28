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

static IDataBar Bar(double close) =>
    new DataBar(DateTime.Today, close, close, close, close, 10, 0);

// Independent window sum, followed by the public JMA on the entire series.
// Leading gaps and interruptions must restart the calculation in both paths.
static double[] Raw(IDataBar[] bars, int n)
{
    var result = Enumerable.Repeat(double.NaN, bars.Length).ToArray();
    int k = (int)Math.Floor(n * 0.5) + 1, start = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        if (!double.IsFinite(bars[i].Close)) { start = i + 1; continue; }
        if (i - k < start || i - n + 1 < start) continue;
        decimal total = 0;
        for (int j = 0; j < n; ++j) total += (decimal)bars[i - j].Close;
        result[i] = (double)((decimal)bars[i-k].Close - total / n);
    }
    return result;
}
void Matrix(IDataBar[] bars)
{
    feed.Bars = bars;
    for (int n = 1; n <= 20; ++n)
    {
        var raw = Raw(bars, n);
        for (int m = 0; m <= 20; ++m)
        for (int p = -100; p <= 100; p += 25)
        {
            var block = new DetrendedPriceOscillator { Period=n, Smooth=m, SmoothPhase=p };
            IList<double> expect = m == 0 ? raw : new JMA { Length=m, Phase=p }.Execute(raw);
            Compare(block.Execute(source), expect, $"N={n} M={m} phase={p}");
        }
    }
}

var dpo = new DetrendedPriceOscillator();
Check(dpo.Period == 14 && dpo.Smooth == 0 && dpo.SmoothPhase == 0, "defaults");
Compare(dpo.Execute(source), [], "empty");
feed.Bars = Enumerable.Range(1, 21).Select(x => Bar(x)).ToArray();
Compare(dpo.Execute(source), Enumerable.Repeat(double.NaN, 13).Concat(Enumerable.Repeat(-1.5, 8)).ToArray(), "linear");
feed.Bars = [Bar(1), Bar(7), Bar(4)];
Compare(new DetrendedPriceOscillator { Period=1 }.Execute(source), [double.NaN, -6, 3], "N=1");
Compare(new DetrendedPriceOscillator { Period=2 }.Execute(source), [double.NaN, double.NaN, -4.5], "N=2");
Compare(new DetrendedPriceOscillator { Period=3 }.Execute(source), [double.NaN, double.NaN, -3], "N=3");
feed.Bars = Enumerable.Repeat(Bar(0.1), 400).ToArray();
Check(dpo.Execute(source).Skip(13).All(x => x == 0), "flat");
feed.Bars = Enumerable.Repeat(Bar(1e14), 14).ToArray();
feed.Bars[5] = Bar(1e14 + 0.125);
Check(dpo.Execute(source)[13] == 13 * 0.125 / 14, "small move");
feed.Bars = [Bar(double.MaxValue), Bar(-double.MaxValue), Bar(double.MaxValue)];
Check(Math.Abs(new DetrendedPriceOscillator { Period=3 }.Execute(source)[2] / double.MaxValue - 2.0/3) < 1e-14, "overflow");
var random = new Random(149);
var sample = Enumerable.Range(0, 685).Select(_ => Bar(random.Next(-200, 201) * 0.25)).ToArray();
sample[3] = Bar(double.NaN);
sample[289] = Bar(double.PositiveInfinity);
sample[290] = Bar(double.NegativeInfinity);
Matrix(sample);
foreach (int m in new[] { 0, 7, 20 })
{
    feed.Bars = sample;
    var block = new DetrendedPriceOscillator { Smooth=m, SmoothPhase=25 };
    var full = block.Execute(source);
    if (m > 0)
    {
        var raw = dpo.Execute(source);
        int start = 291 + 13;
        Check(full.Skip(start).Take(m+60).SequenceEqual(raw.Skip(start).Take(m+60)), "restart");
        Check(full[start+m+60] != raw[start+m+60], "first filtered value");
        block.SmoothPhase = 0;
        Check(!full.SequenceEqual(block.Execute(source)), "intermediate phase");
        block.SmoothPhase = 25;
    }
    for (int i = 0; i <= sample.Length; ++i)
    {
        feed.Bars = sample[..i];
        Check(block.Execute(source).SequenceEqual(full.Take(i)), "stable closed bars");
    }
    feed.Bars[600] = Bar(1000);
    var revised = block.Execute(source);
    Check(full.Take(600).SequenceEqual(revised.Take(600)) && revised[600] != full[600], "input correction");
}
foreach (var bad in new DetrendedPriceOscillator[] { new() { Period=0 }, new() { Period=21 },
    new() { Smooth=-1 }, new() { Smooth=21 }, new() { SmoothPhase=-101 }, new() { SmoothPhase=101 } })
{
    try { bad.Execute(source); throw new Exception("Invalid parameter accepted"); }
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
    Console.WriteLine($"Lab bars={actual.Length}, 3780 configurations.");
}
Console.WriteLine($"DPO passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
