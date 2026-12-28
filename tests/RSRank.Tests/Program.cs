using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}
static IDataBar Bar(double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), c, h, l, c, 1, 0);
static IDataBar Point(double value) => Bar(value, value, value);
void Check(double value, double expected, string id, double tolerance = 2e-10)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) : !(Math.Abs(value - expected) <= tolerance))
        throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    checks++;
}
var block = new RSRank();
if ((block.AtrPeriod, block.LongTermPeriod, block.ShortTermPeriod, block.postSmooth) != (10, 100, 15, 0))
    throw new Exception("defaults");

IList<double> Run(ISecurity source, int a, int l, int s, int smooth)
{
    block.AtrPeriod = a;
    block.LongTermPeriod = l;
    block.ShortTermPeriod = s;
    block.postSmooth = smooth;
    var result = block.Execute(source);
    if (result.Count != source.Bars.Count) throw new Exception("length");
    return result;
}

// Independent reference: three true range candidates, decimal running
// average, then distance from the midpoint of the two historical closes.
static decimal[] Atr(IDataBar[] bars, int period)
{
    var values = new decimal[bars.Length];
    decimal total = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        decimal hi = (decimal)bars[i].High, lo = (decimal)bars[i].Low;
        decimal prev = i == 0 ? lo : (decimal)bars[i - 1].Close;
        decimal range = Math.Max(hi - lo, Math.Max(Math.Abs(hi - prev), Math.Abs(lo - prev)));
        total += range;
        values[i] = i <= period ? total / (i + 1)
            : values[i - 1] + (range - values[i - 1]) / period;
    }
    return values;
}
static double[] Raw(decimal[] close, decimal[] atr, int l, int s)
{
    var values = new double[close.Length];
    for (int i = 0; i < close.Length; i++)
        values[i] = i < Math.Max(l, s) ? double.NaN : atr[i] == 0 ? 0
            : (double)((close[i] - (close[i - l] + close[i - s]) / 2) / atr[i]);
    return values;
}

var pulse = Enumerable.Repeat(100d, 212).Select(Point).ToArray();
var flat = pulse.ToArray();
pulse[101] = Point(110);
for (int j = 0; j <= 10; j++)
{
    var clean = Run(Source(flat), 10, 100, 15, j);
    var jump = Run(Source(pulse), 10, 100, 15, j);
    for (int i = 0; i <= 100; i++)
    {
        Check(clean[i], i < 100 ? double.NaN : 0, "flat");
        Check(jump[i], clean[i], "future pulse", 0);
    }
    Check(jump[101], 10, "jump");
    foreach (int n in new[] { 0, 1, 2, 15, 99, 100, 101, 102, 165, 171, 190 })
    {
        var prefix = Run(Source(pulse[..n]), 10, 100, 15, j);
        for (int i = 0; i < n; i++) Check(prefix[i], jump[i], "prefix", 0);
    }
}
var sample = Enumerable.Range(0, 265).Select(i =>
{
    double c = (i % 23) * 0.25 - (i % 7) + i * 0.125;
    return Bar(c + (i % 3), c - i % 4, c);
}).ToArray();
var shortSample = sample[..108];
var quotes = Source(shortSample);
var closes = shortSample.Select(b => (decimal)b.Close).ToArray();
for (int a = 1; a <= 100; a++)
{
    var atr = Atr(shortSample, a);
    for (int l = 1; l <= 100; l++)
        for (int s = 1; s <= 30; s++)
        {
            var expected = Raw(closes, atr, l, s);
            var actual = Run(quotes, a, l, s, 0);
            for (int i = 0; i < actual.Count; i++) Check(actual[i], expected[i], "period grid");
        }
}
void Verify(IDataBar[] bars)
{
    var source = Source(bars);
    var price = bars.Select(b => (decimal)b.Close).ToArray();
    foreach (int a in new[] { 1, 10, 30, 100 })
    {
        var atr = Atr(bars, a);
        foreach (var (l,s) in new[] { (1,1), (1,30), (15,15), (30,1), (100,15), (100,30) })
        {
            var raw = Raw(price, atr, l, s);
            for (int j = 0; j <= 10; j++)
            {
                var actual = Run(source, a, l, s, j);
                var basis = Run(source, a, l, s, 0);
                var smoothed = j == 0 ? basis : new JMA { Length = j, Phase = 100 }.Execute(basis);
                for (int i = 0; i < bars.Length; i++)
                {
                    Check(basis[i], raw[i], "reference");
                    Check(actual[i], smoothed[i], "JMA", 0);
                }
            }
        }
    }
}
Verify(sample);
foreach (var bad in new[] { Point(double.NaN), Point(double.PositiveInfinity), Bar(2, 3, 2) })
{
    var broken = sample.Concat(new[] { bad }).Concat(sample).ToArray();
    foreach (var smooth in new[] { 0, 1, 5, 10 })
    {
        var reset = Run(Source(broken), 10, 15, 7, smooth);
        var original = Run(Source(sample), 10, 15, 7, smooth);
        Check(reset[sample.Length], double.NaN, "gap");
        for (int i = 0; i < sample.Length; i++)
        {
            Check(reset[i], original[i], "before gap", 0);
            Check(reset[sample.Length + 1 + i], original[i], "after gap", 0);
        }
    }
}
var clamped = Run(quotes, 0, 101, 100, -1);
var boundary = Run(quotes, 1, 100, 30, 0);
for (int i = 0; i < quotes.Bars.Count; i++) Check(clamped[i], boundary[i], "clamp", 0);
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(),
        b.GetProperty("close").GetDouble())).ToArray();
    Verify(bars);
    foreach (int j in new[] { 0, 1, 5, 10 })
    {
        var row = data.RootElement.GetProperty(j == 0 ? "Both" : "Both" + j);
        var actual = Run(Source(bars), 10, 100, 15, j);
        int i = 0;
        foreach (var value in row.EnumerateArray())
            Check(actual[i++], value.ValueKind == JsonValueKind.String ? double.NaN : value.GetDouble(), "Lab");
    }
}
Console.WriteLine($"RSRank: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
