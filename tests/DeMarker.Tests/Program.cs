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
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-11))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double high, double low = 0) =>
    new DataBar(DateTime.Today, low, high, low, low, 10, 0);

// Scan each window chronologically. Compare the complete result with an
// independent composition of the raw DeMarker series and the public JMA block.
static IList<double> Reference(IDataBar[] bars, int period, int smooth)
{
    var raw = Enumerable.Repeat(double.NaN, bars.Length).ToArray();
    int valid = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = bars[i];
        if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) || b.High < b.Low)
        {
            valid = 0;
            continue;
        }
        if (++valid <= period) continue;
        double u = 0, d = 0;
        for (int j = i - period; j < i; ++j)
        {
            double dh = bars[j+1].High - bars[j].High, dl = bars[j+1].Low - bars[j].Low;
            if (dh > 0) u += dh;
            if (dl < 0) d -= dl;
        }
        raw[i] = u + d == 0 ? 0.5 : u / (u + d);
    }
    return smooth == 0 ? raw : new JMA { Length = smooth, Phase = 100 }.Execute(raw);
}
void Matrix(IDataBar[] bars)
{
    feed.Bars = bars;
    var handler = new DeMarker();
    for (int n = 1; n <= 20; ++n)
    for (int m = 0; m <= 20; ++m)
    {
        handler.Period = n;
        handler.postSmooth = m;
        var got = handler.Execute(source);
        Compare(got, Reference(bars, n, m), $"{n}/{m}");
        if (m == 0) Check(got.All(x => double.IsNaN(x) || x is >= 0 and <= 1), "bounds");
    }
}
var block = new DeMarker();
Check(block.Period == 15 && block.postSmooth == 0, "defaults");
Matrix([]);
Matrix([Bar(1)]);
Matrix(Enumerable.Repeat(Bar(1), 140).ToArray());
Matrix(Enumerable.Range(0, 100).Select(i => Bar(200-i, i)).ToArray());
var single = new DeMarker { Period = 1 };
feed.Bars = [Bar(10, 5), Bar(13, 4), Bar(12, 6), Bar(12, 3), Bar(14, 3)];
Compare(single.Execute(source), [double.NaN, 0.75, 0.5, 0, 1], "both, inside, lower low, higher high");
feed.Bars = [Bar(double.MaxValue, double.MaxValue), Bar(double.MaxValue, -double.MaxValue)];
Check(single.Execute(source)[1] == 0, "overflow in one difference");
feed.Bars = [Bar(0), Bar(double.MaxValue, -double.MaxValue)];
Check(single.Execute(source)[1] == 0.5, "overflow in total");
feed.Bars = [Bar(0), Bar(double.Epsilon)];
Check(single.Execute(source)[1] == 1, "tiny move");
var flat = Enumerable.Range(0, 130).Select(i => Bar((i % 40) switch
    { 0 => 123.5, 1 or 39 => 0.1, 2 => 0.2, _ => 0.4 })).ToArray();
Matrix(flat);
Check(block.Execute(source)[58] == 0.5, "no rounding residue after last move expires");
var rng = new Random(148);
var sample = Enumerable.Range(0, 700).Select(i => i switch {
    152 => Bar(double.NaN), 313 => Bar(0, 1), 314 => Bar(0, double.NegativeInfinity),
    < 52 => Bar(10), >= 338 and < 396 => Bar(700),
    _ => Bar(95 + rng.NextDouble() * 45, 50 + rng.NextDouble() * 10)
}).ToArray();
Matrix(sample);
foreach (int m in new[] { 0, 1, 7, 20 })
{
    feed.Bars = sample;
    block.postSmooth = m;
    var full = block.Execute(source);
    for (int n = 0; n <= sample.Length; ++n)
    {
        feed.Bars = sample[..n];
        Compare(block.Execute(source), full.Take(n).ToArray(), "closed bars");
    }
    var changed = sample.ToArray();
    changed[600] = Bar(10_000);
    feed.Bars = changed;
    var revised = block.Execute(source);
    Check(full.Take(600).SequenceEqual(revised.Take(600)) && revised[600] != full[600], "input correction");
}
foreach (var bad in new DeMarker[] { new() { Period=0 }, new() { Period=21 },
    new() { postSmooth=-1 }, new() { postSmooth=21 } })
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
    Console.WriteLine($"Lab bars={actual.Length}, 420 configurations.");
}
Console.WriteLine($"DeMarker passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
