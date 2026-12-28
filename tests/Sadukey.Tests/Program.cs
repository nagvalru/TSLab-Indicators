using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
var block = new Sadukey();
static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), o, h, l, c, 1, 0);

IList<double> Run(IDataBar[] bars)
{
    var values = block.Execute(Source(bars));
    if (values.Count != bars.Length) throw new Exception("length");
    return values;
}

void Check(double value, double expected, string id)
{
    if (!value.Equals(expected)) throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    checks++;
}

// Independent reference: retain both filters and the OHLC average.
decimal[] weights =
[
    0.11859648m, 0.11781324m, 0.11548308m, 0.11166411m, 0.10645106m, 0.09997253m,
    0.09238688m, 0.08387751m, 0.07464713m, 0.06491178m, 0.05489443m, 0.04481833m,
    0.03490071m, 0.02534672m, 0.01634375m, 0.00805678m, 0.00062421m, -0.00584512m,
    -0.01127391m, -0.01561738m, -0.01886307m, -0.02102974m, -0.02216516m, -0.02234315m,
    -0.02165992m, -0.02022973m, -0.01818026m, -0.01564777m, -0.01277219m, -0.00969230m,
    -0.00654127m, -0.00344276m, -0.00050728m, 0.00217042m, 0.00451354m, 0.00646441m,
    0.00798513m, 0.00905725m, 0.00968091m, 0.00987326m, 0.00966639m, 0.00910488m,
    0.00824306m, 0.00714199m, 0.00586655m, 0.00448255m, 0.00305396m, 0.00164061m,
    0.00029596m, -0.00093445m, -0.00201426m, -0.00291701m, -0.00362661m, -0.00413703m,
    -0.00445206m, -0.00458437m, -0.00455457m, -0.00439006m, -0.00412379m, -0.00379323m,
    -0.00343966m, -0.00310850m, -0.00285188m, -0.00273508m, -0.00274361m, 0.01018757m
];
void Verify(IDataBar[] bars)
{
    var output = Run(bars);
    for (int i = 0; i < bars.Length; i++)
    {
        if (i < 65)
        {
            Check(output[i], double.NaN, "warm-up");
            continue;
        }
        decimal a = 0, b = 0;
        for (int j = 0; j < 66; j++)
        {
            var bar = bars[i - j];
            decimal open = (decimal)bar.Open, close = (decimal)bar.Close;
            decimal mean = (open + close + (decimal)bar.High + (decimal)bar.Low) / 4;
            a += weights[j] * (mean + close) / 2;
            b += weights[j] * (mean + open) / 2;
        }
        Check(output[i], Math.Sign(a - b), "two filters");
    }
}

var flat = Bar(100, 100, 100, 100);
var random = new Random(187);
var sample = Enumerable.Range(0, 1000).Select(i =>
{
    double p = 100 + random.Next(1000) / 10.0, c = p + random.Next(-40, 41);
    return Bar(p, Math.Max(p, c) + 2, Math.Min(p, c) - 1, c);
}).ToArray();
Verify(sample);
var all = Run(sample);
for (int n = 0; n <= 200; n++)
{
    var cut = Run(sample[..n]);
    for (int i = 0; i < n; i++) Check(cut[i], all[i], "prefix");
}
var gaps = Enumerable.Range(0, 190).Select(i =>
{
    double p = i < 80 ? 100 : 150;
    return Bar(p, p + 1, p - 4, p);
}).ToArray();
Verify(gaps);
Check(Run(gaps)[80], 0, "gap without bodies");
var wicks = sample.Select(b => Bar(b.Open, b.High + 300, b.Low - 40, b.Close)).ToArray();
var other = Run(wicks);
for (int i = 0; i < sample.Length; i++) Check(other[i], all[i], "wick invariance");
foreach (var (p, close) in new[] { (100d, 101d), (1e12, 1e12 + 0.001), (0d, double.Epsilon),
    (-double.MaxValue, double.MaxValue), (10d, 1d), (1d, Math.BitDecrement(1d)) })
{
    var pulse = Enumerable.Repeat(Bar(p, p, p, p), 170).ToArray();
    pulse[80] = Bar(p, Math.Max(p, close), Math.Min(p, close), close);
    var values = Run(pulse);
    for (int i = 65; i < pulse.Length; i++)
        Check(values[i], i >= 80 && i < 146 ? Math.Sign(weights[i - 80]) * Math.Sign(close - p) : 0, "pulse");
}
foreach (double scale in new[] { 1.0, Math.ScaleB(1, 980), Math.ScaleB(1, -1040) })
{
    double up = 11781324 * scale, down = 11859648 * scale;
    foreach (var q in new[] { Math.BitDecrement(up), up, Math.BitIncrement(up) })
    {
        var series = Enumerable.Repeat(flat, 66).ToArray();
        series[64] = Bar(down, down, 0, 0);
        series[65] = Bar(0, q, 0, q);
        Check(Run(series)[65], q.CompareTo(up), "tie and adjacent values");
    }
}
foreach (var invalid in new[] { Bar(double.NaN, 1, 0, 0), Bar(0, 1, 0, double.PositiveInfinity) })
{
    var data = Run([..sample, invalid, ..sample]);
    Check(data[sample.Length], double.NaN, "bad input");
    for (int i = 0; i < sample.Length; i++) Check(data[i + sample.Length + 1], all[i], "restart");
}

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Verify(bars);
    var output = Run(bars);
    int i = 0;
    foreach (var value in data.RootElement.GetProperty("Direction").EnumerateArray())
        Check(output[i++], value.ValueKind == JsonValueKind.String ? double.NaN : value.GetDouble(), "Lab");
    if (i != bars.Length) throw new Exception("Lab length");
}
Console.WriteLine($"Sadukey: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
