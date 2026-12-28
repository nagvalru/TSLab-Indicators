using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
var block = new RVI();
if (block.Length != 20 || block.Trigger) throw new Exception("defaults");

static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), o, h, l, c, 1, 0);

IList<double> Run(IDataBar[] bars, int n, bool previous = false)
{
    block.Length = n;
    block.Trigger = previous;
    var values = block.Execute(Source(bars));
    if (values.Count != bars.Length) throw new Exception("length");
    return values;
}

void Check(double value, double expected, string id, double tolerance = 2e-12)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) : !(Math.Abs(value - expected) <= tolerance))
        throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    checks++;
}

// Independent definition: smooth each candle with the three before it,
// then sum those values. Decimal inputs avoid subtracting rounded quotes.
static double Reference(IDataBar[] bars, int end, int n)
{
    if (end < n + 2) return double.NaN;
    decimal body = 0, range = 0;
    for (int j = 0; j < n; j++)
    {
        for (int k = 0; k < 4; k++)
        {
            var b = bars[end - j - k];
            if (b == null || !double.IsFinite(b.Open) || !double.IsFinite(b.Close)
                || !double.IsFinite(b.High) || !double.IsFinite(b.Low) || b.High < b.Low)
                return double.NaN;
            int w = k == 1 || k == 2 ? 2 : 1;
            body += w * ((decimal)b.Close - (decimal)b.Open);
            range += w * ((decimal)b.High - (decimal)b.Low);
        }
    }
    return range == 0 ? 0 : (double)(body / range);
}

void Verify(IDataBar[] bars, bool prefixes)
{
    for (int n = 1; n <= 50; n++)
    {
        var main = Run(bars, n);
        var trigger = Run(bars, n, true);
        double previous = double.NaN;
        for (int i = 0; i < bars.Length; i++)
        {
            var b = bars[i];
            bool gap = b == null || !double.IsFinite(b.Open) || !double.IsFinite(b.Close)
                || !double.IsFinite(b.High) || !double.IsFinite(b.Low) || b.High < b.Low;
            double expected = Reference(bars, i, n);
            Check(main[i], expected, "RVI");
            Check(trigger[i], gap ? double.NaN : previous, "Trigger");
            if (double.IsFinite(main[i]) && Math.Abs(main[i]) > 1 + 1e-14)
                throw new Exception("outside range");
            previous = expected;
        }
        if (!prefixes) continue;
        foreach (bool delayed in new[] { false, true })
        {
            var full = delayed ? trigger : main;
            for (int size = 0; size <= bars.Length; size++)
            {
                var shortRun = Run(bars[..size], n, delayed);
                for (int i = 0; i < size; i++) Check(shortRun[i], full[i], "prefix", 0);
            }
        }
    }
}

var random = new Random(185);
var sample = Enumerable.Range(0, 159).Select(i =>
{
    double o = random.Next(-70, 90), c = o + random.Next(-7, 8);
    return Bar(o, Math.Max(o, c) + random.Next(5), Math.Min(o, c) - random.Next(5), c);
}).ToArray();
Verify(sample, true);
var gaps = sample.Concat(sample).ToArray();
gaps[59] = Bar(double.NaN, 1, 0, 0);
gaps[120] = Bar(0, double.PositiveInfinity, 0, 1);
gaps[134] = Bar(1, 0, 1, 1);
gaps[201] = null!;
gaps[257] = Bar(0, 2, 0, double.NaN);
Verify(gaps, false);
var flat = Enumerable.Repeat(Bar(5, 5, 5, 5), 164).ToArray();
Verify(flat, false);
flat[54] = Bar(5, 9, 5, 9);
flat[109] = Bar(5, 5, 2, 2);
Verify(flat, false);
var positive = Bar(1, 2, 1, 2);
var negative = Bar(2, 2, 1, 1);
IDataBar[] four = [negative, positive, positive, negative];
Check(Run(four, 1)[3], 1.0 / 3, "weights at period one");
Check(Run(four, 1, true)[3], double.NaN, "no earlier reading");
Check(Run([..four, positive], 1, true)[4], 1.0 / 3, "one bar lag");
foreach (double scale in new[] { 1e-290, 1e-120, 1e130, double.MaxValue })
{
    var up = Bar(-scale, scale, -scale, scale);
    var down = Bar(scale, scale, -scale, -scale);
    var extreme = Enumerable.Repeat(up, 64).Concat(Enumerable.Repeat(down, 64)).ToArray();
    var y = Run(extreme, 50);
    Check(y[52], 1, "full rise");
    Check(y[^1], -1, "full drop");
}
var jump = Enumerable.Repeat(positive, 116).ToArray();
jump[53] = Bar(1e130, 1e130, -1e130, -1e130);
Check(Run(jump, 50)[106], 1, "oversized candle expired", 0);
foreach (int n in new[] { -1, 0, 51, 1000 })
{
    var bounded = Run(sample, Math.Clamp(n, 1, 50));
    var other = Run(sample, n);
    for (int i = 0; i < sample.Length; i++) Check(other[i], bounded[i], "clamp", 0);
}

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Verify(bars, false);
    foreach (string key in new[] { "Base1", "Base3", "Base4", "Base20", "Base50", "Prev20" })
    {
        var output = Run(bars, int.Parse(key[4..]), key == "Prev20");
        int i = 0;
        foreach (var value in data.RootElement.GetProperty(key).EnumerateArray())
            Check(output[i++], value.ValueKind == JsonValueKind.String ? double.NaN : value.GetDouble(), key);
        if (i != bars.Length) throw new Exception("Lab length");
    }
}
Console.WriteLine($"RVI: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
