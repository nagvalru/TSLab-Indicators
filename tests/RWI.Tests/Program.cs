using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
var block = new RWI();
if (block.RWIperiod != 20 || block.Lows || block.postSmooth != 0) throw new Exception("defaults");

static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), o, h, l, c, 1, 0);

IList<double> Run(IDataBar[] bars, int n, bool down = false, int smooth = 0)
{
    block.RWIperiod = n;
    block.Lows = down;
    block.postSmooth = smooth;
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

// Independent forward scan of candidate intervals in decimal prices.
void Verify(IDataBar[] bars)
{
    var tr = new decimal[bars.Length];
    for (int i = 0; i < bars.Length; i++)
    {
        var b = bars[i];
        double c = i == 0 ? b.Close : bars[i - 1].Close;
        tr[i] = (decimal)Math.Max(b.High, c) - (decimal)Math.Min(b.Low, c);
    }
    for (int period = 3; period <= 40; period++)
    {
        var rise = Run(bars, period);
        var fall = Run(bars, period, true);
        for (int i = 0; i < bars.Length; i++)
        {
            double up = i < period ? double.NaN : 0, down = up;
            if (i >= period)
            {
                decimal total = 0;
                for (int k = i - period; k < i; k++) total += tr[k];
                for (int k = i - period; k <= i - 2; k++)
                {
                    if (total > 0)
                    {
                        double scale = (double)(total / (i - k)) * Math.Sqrt(i - k);
                        var first = bars[k + 1];
                        up = Math.Max(up, (double)((decimal)bars[i].High - (decimal)first.Low) / scale);
                        down = Math.Max(down, (double)((decimal)first.High - (decimal)bars[i].Low) / scale);
                    }
                    total -= tr[k];
                }
            }
            Check(rise[i], up, "rise", 3e-10);
            Check(fall[i], down, "fall", 3e-10);
        }
    }
}

var same = Bar(100, 101, 99, 100);
var flat = Bar(100, 100, 100, 100);
var input = Enumerable.Repeat(same, 286).ToArray();
foreach (bool down in new[] { false, true })
{
    for (int i = 0; i <= 21; i++)
    {
        var shortSeries = Run(input[..i], 20, down, 3);
        for (int j = 0; j < i; j++)
            Check(shortSeries[j], j < 20 ? double.NaN : 1 / Math.Sqrt(2), "first valid value");
    }
    foreach (double scale in new[] { 1e-290, 1e130, double.MaxValue })
    {
        var extreme = Enumerable.Repeat(Bar(0, scale, -scale, 0), 50).ToArray();
        Check(Run(extreme, 40, down)[40], 1 / Math.Sqrt(2), "large or small prices");
    }
}
Verify(input);
var jump = Enumerable.Repeat(flat, 130).ToArray();
jump[46] = Bar(100, 113, 90, 100);
Verify(jump);
Check(Run(jump, 20)[46], 0, "no preceding range");
Check(Run(jump, 20)[47], 10 * Math.Sqrt(2) / 23, "jump enters baseline");
Check(Run(jump, 20)[67], 0, "jump leaves baseline");
var random = new Random(186);
var sample = Enumerable.Range(0, 420).Select(i =>
{
    double p = 90 + random.Next(300) / 10.0;
    return Bar(p, p + random.Next(6), p - random.Next(6), p);
}).ToArray();
Verify(sample);
foreach (int n in new[] { 3, 20, 40 })
foreach (bool down in new[] { false, true })
{
    var raw = Run(sample, n, down);
    foreach (int length in Enumerable.Range(0, 21))
    {
        var smooth = Run(sample, n, down, length);
        var cut = Run(sample[..231], n, down, length);
        for (int i = 0; i < cut.Count; i++)
        {
            Check(cut[i], smooth[i], "closed history", 0);
            if (i < n + length + 60) Check(cut[i], raw[i], "initial series", 0);
        }
        foreach (var bad in new[] { Bar(0, double.NaN, 0, 0), Bar(0, 1, 0, double.PositiveInfinity), Bar(1, 0, 2, 1) })
        {
            var broken = Run([..sample, bad, ..sample], n, down, length);
            Check(broken[sample.Length], double.NaN, "gap");
            for (int i = 0; i < sample.Length; i++)
                Check(broken[i + sample.Length + 1], smooth[i], "restart", 0);
        }
    }
}
foreach (int n in new[] { -1, 2, 41 })
foreach (int length in new[] { -1, 21 })
{
    var bounded = Run(sample, Math.Clamp(n, 3, 40), true, Math.Clamp(length, 0, 20));
    var other = Run(sample, n, true, length);
    for (int i = 0; i < sample.Length; i++) Check(other[i], bounded[i], "clamp", 0);
}

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Verify(bars);
    foreach (string key in new[] { "BestUp", "BestDown", "SmoothUp", "SmoothDown" })
    {
        var output = Run(bars, 3, key.EndsWith("Down"), key.StartsWith("Smooth") ? 3 : 0);
        int i = 0;
        foreach (var value in data.RootElement.GetProperty(key).EnumerateArray())
            Check(output[i++], value.ValueKind == JsonValueKind.String ? double.NaN : value.GetDouble(), key, 3e-10);
        if (i != bars.Length) throw new Exception("Lab length");
    }
}
Console.WriteLine($"RWI: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
