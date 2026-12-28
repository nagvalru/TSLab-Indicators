using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new Exception(id);
    ++checks;
}
void Check(IList<double> actual, IList<double> expected, string id)
{
    Require(actual.Count == expected.Count, "length " + id);
    for (int i = 0; i < actual.Count; i++)
    {
        double a = actual[i], b = expected[i];
        if (double.IsNaN(b) ? !double.IsNaN(a) : !(Math.Abs(a - b) <= 1e-8))
            throw new Exception($"{id} bar {i}: expected {b:R}, got {a:R}");
        ++checks;
    }
}
static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}
static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), o, h, l, c, 1, 0);

// Independent decimal arithmetic on quotes, including ties at the previous level.
static decimal[] Ranges(IDataBar[] bars, int p, bool weighted)
{
    var tr = new decimal[bars.Length];
    var series = new decimal[bars.Length];
    for (int i = 0; i < bars.Length; ++i)
    {
        decimal hi = (decimal)bars[i].High, lo = (decimal)bars[i].Low;
        decimal prev = i == 0 ? lo : (decimal)bars[i - 1].Close;
        tr[i] = Math.Max(hi - lo, Math.Max(Math.Abs(hi - prev), Math.Abs(lo - prev)));
        if (weighted)
        {
            if (i < p - 1) continue;
            for (int j = 0; j < p; j++) series[i] += (p - j) * tr[i - j];
            series[i] /= p * (p + 1) / 2;
        }
        else series[i] = i <= p ? tr.Take(i + 1).Average() : ((p - 1) * series[i - 1] + tr[i]) / p;
    }
    return series;
}
static double[] Levels(IDataBar[] bars, decimal[] ranges, int first, decimal factor)
{
    var levels = Enumerable.Repeat(double.NaN, bars.Length).ToArray();
    decimal level = 0;
    int side = 0;
    for (int i = first; i < bars.Length; ++i)
    {
        decimal close = (decimal)bars[i].Close;
        int direction = i == first ? (bars[i].Close > bars[i].Open ? 1 : -1) :
            close == level ? side : Math.Sign(close - level);
        decimal value = close - direction * factor * ranges[i];
        if (direction != side || direction * (value - level) > 0) level = value;
        levels[i] = (double)level;
        side = direction;
    }
    return levels;
}
void Verify(IDataBar[] bars, JsonElement? lab = null)
{
    var src = Source(bars);
    foreach (bool w in new[] { false, true })
        for (int p = 2; p <= 20; ++p)
        {
            var ranges = Ranges(bars, p, w);
            if (lab is JsonElement data && p is 2 or 5 or 10 or 20)
            {
                var native = data.GetProperty((w ? "Wgt" : "Legacy") + p).EnumerateArray().Select(v => v.GetDouble()).ToArray();
                Check(native, ranges.Select(r => (double)r).ToArray(), "TSLab ATR");
            }
            for (int k = 1; k <= 100; ++k)
            {
                var handler = new NRTRWATR { AtrPeriod = p, Coeff = k / 10.0, WATR = w };
                var actual = handler.Execute(src);
                Check(actual, Levels(bars, ranges, w ? p - 1 : 0, k / 10m), $"N{p} K{k} W{w}");
                if (k is 1 or 10 or 100)
                    foreach (int end in new[] { 1, 2, p - 1, p, p + 1, bars.Length - 1 })
                        Require(actual.Take(end).SequenceEqual(handler.Execute(Source(bars[..end]))), "prefix");
            }
        }
}

var nrtr = new NRTRWATR();
Require(nrtr.AtrPeriod == 10 && nrtr.Coeff == 1 && !nrtr.WATR, "defaults");
var rand = new Random(169);
var sample = Enumerable.Range(0, 187).Select(i =>
{
    double x = rand.Next(-150, 300) / 10.0;
    return Bar(x - 0.1, x + 0.3, x - 0.2, x);
}).ToArray();
Verify(sample);
var flat = Enumerable.Repeat(Bar(100, 100, 100, 100), 30).ToArray();
foreach (bool weighted in new[] { true, false })
{
    nrtr.WATR = weighted;
    for (int n = 0; n <= 14; n++)
        Check(nrtr.Execute(Source(flat[..n])), Enumerable.Range(0, n).Select(i => weighted && i < 9 ? double.NaN : 100d).ToArray(), "flat");
    var gap = sample[..18].Concat(new[] { Bar(0, double.NaN, 0, 0) }).Concat(sample[..21]).ToArray();
    var values = nrtr.Execute(Source(gap));
    Require(double.IsNaN(values[18]), "gap");
    Check(values.Skip(19).ToArray(), nrtr.Execute(Source(sample[..21])), "restart");
}
var touch = new NRTRWATR { AtrPeriod = 2, Coeff = 0.3 };
foreach (int sign in new[] { -1, 1 })
{
    var first = Bar(sign * 0.9, sign > 0 ? 1.1 : -0.8, sign > 0 ? 0.8 : -1.1, sign);
    var bars = new[] { first, Bar(0, 1.2, -1.2, sign * 0.91), Bar(0, 1.2, -1.2, sign * 0.90999) };
    var outp = touch.Execute(Source(bars));
    Require(outp[0] == outp[1] && sign * outp[2] > 0.91, "touch then cross");
}
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Verify(bars, data.RootElement);
}
Console.WriteLine($"NRTRWATR: {checks:N0} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
