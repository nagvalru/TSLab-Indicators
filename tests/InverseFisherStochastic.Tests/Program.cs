using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var defaults = new InverseFisherStochastic();
if (defaults.NBars != 50 || defaults.MAperiod != 9) throw new Exception("Defaults");
int checks = 0;
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
IList<double> Run(InverseFisherStochastic indicator, Row[] data)
{
    feed.Bars = data.Select((r, i) => (IDataBar)new DataBar(
        new DateTime(2026, 1, 1).AddMinutes(i), r.C, r.H, r.L, r.C, 1, 0)).ToArray();
    return indicator.Execute(security);
}

void Check(Row[] data, int range, int length, bool prefixes = false)
{
    var ind = new InverseFisherStochastic { NBars = range, MAperiod = length };
    var y = Run(ind, data);
    if (y.Count != data.Length) throw new Exception("Length");
    var centered = new double[data.Length];
    for (int i = 0; i < data.Length; ++i)
    {
        var part = data[Math.Max(0, i - range + 1)..(i + 1)];
        double h = part.Max(x => x.H), l = part.Min(x => x.L);
        bool invalid = part.Any(r => !double.IsFinite(r.H) || !double.IsFinite(r.L) || r.L > r.H);
        double k = invalid || !double.IsFinite(data[i].C) ? double.NaN
            : h == l ? 0 : (data[i].C - l) / (h - l) * 100;
        centered[i] = ((k < 0 ? 0.1 : k > 100 ? 99.9 : k) - 50) / 10;
        double expected = 0;
        if (i + 1 >= length)
        {
            double q = 0;
            for (int lag = 0; lag < length; lag++)
                q += centered[i - lag] * (length - lag);
            double exp = Math.Exp(4 * q / (length * (length + 1)));
            expected = (exp - 1) / (exp + 1);
        }
        if (double.IsNaN(expected) ? !double.IsNaN(y[i]) : !(Math.Abs(y[i] - expected) < 1e-12))
            throw new Exception($"Bar {i}, range={range}, smoothing={length}: {y[i]:R} vs {expected:R}");
        if (prefixes && !Run(ind, data[..(i + 1)])[^1].Equals(y[i]))
            throw new Exception($"Prefix {i}");
        ++checks;
    }
}

Row[] sample = Enumerable.Range(0, 340).Select(i =>
{
    double c = 400 + 17 * Math.Sin(i * .07) + i % 13 + (i % 7) * .1;
    return new Row(c + i % 4, c - i % 5, c);
}).ToArray();
foreach (int n in new[] { 0, 1, 2, 8, 9, 10, 49, 50, 51, 58 })
    Check(sample[..n], 50, 9, true);
var rising = Enumerable.Repeat(new Row(100, 0, 100), 12).ToArray();
var first = Run(defaults, rising);
if (first.Take(8).Any(v => v != 0) || first[8] != Math.Tanh(5))
    throw new Exception("First full smoothing window");
var flat = Enumerable.Repeat(new Row(7, 7, 7), 120).ToArray();
Check(flat, 50, 9);
if (Run(defaults, flat)[8] != Math.Tanh(-5)) throw new Exception("StochK on a flat range");
Check([new(8, 3, 5.5), new(6, 2, 6), new(6, 2, 2), new(6, 2, 9), new(6, 2, 0)], 1, 1);
var missing = sample.ToArray();
missing[42] = new Row(double.NaN, 5, 6);
missing[160] = new Row(7, double.NaN, 6);
missing[201] = new Row(7, 5, double.NaN);
missing[260] = new Row(4, 5, 6);
foreach (int n in new[] { 1, 2, 9, 50 })
    Check(missing, 10, n, true);
for (int p = 1; p <= 100; ++p)
    Check(sample, p, (p - 1) % 50 + 1);
Row[]? real = null;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    real = data.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        new Row(b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(),
            b.GetProperty("close").GetDouble())).ToArray();
    if (real.Length < 100) throw new Exception("Insufficient data");
}
foreach (int p in new[] { 1, 2, 5, 14, 50, 100 })
foreach (int n in new[] { 1, 2, 9, 20, 50 })
{
    Check(sample, p, n);
    if (real != null) Check(real, p, n);
}
Console.WriteLine($"InverseFisherStochastic passed {checks} values, real bars {real?.Length ?? 0}.");

record Row(double H, double L, double C);

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
