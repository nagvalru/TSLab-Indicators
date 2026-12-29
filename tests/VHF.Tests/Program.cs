using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
var start = new DateTime(2026, 12, 10);
var vhf = new VHF();
Require(vhf.N == 28, "Default");
IDataBar Bar(double h, double l, double c, int i = 0)
    => new DataBar(start.AddMinutes(i), c, h, l, c, 7, 0);
IDataBar Point(double v) => Bar(v, v, v);
double[] Run(IDataBar[] bars, int n = 28)
{
    vhf.N = n;
    var sec = DispatchProxy.Create<ISecurity, Feed>();
    ((Feed)(object)sec).Data = bars;
    var result = vhf.Execute(sec);
    Require(result.Count == bars.Length, "Bar count");
    return result.ToArray();
}

// A separate reference in decimal arithmetic for ordinary quotes.
void Verify(IDataBar[] data, int n)
{
    var a = Run(data, n);
    for (int i = 0; i < a.Length; ++i)
    {
        if (i < n)
        {
            Require(double.IsNaN(a[i]), "Warm-up");
            continue;
        }
        var window = data[(i - n + 1)..(i + 1)];
        decimal span = (decimal)window.Max(b => b.High) - (decimal)window.Min(b => b.Low);
        decimal distance = 0;
        for (int j = i; j > i - n; --j)
            distance += Math.Abs((decimal)data[j].Close - (decimal)data[j - 1].Close);
        if (distance == 0) Require(double.IsNaN(a[i]), "Zero path");
        else
        {
            double ratio = (double)(span / distance);
            Require(Math.Abs(a[i] - ratio) <= 2e-11 * ratio, $"N={n}, i={i}, expected {ratio}, actual {a[i]}");
            Require(double.IsFinite(a[i]) && a[i] >= 0, "Invalid ratio");
        }
    }
}

var rng = new Random(201);
var sample = Enumerable.Range(0, 1700).Select(i =>
{
    int c = rng.Next(-90000, 110000);
    return Bar((c + rng.Next(3000)) / 100.0, (c - rng.Next(3000)) / 100.0, c / 100.0, i);
}).ToArray();
for (int n = 10; n <= 30; ++n)
{
    Verify(sample, n);
    var full = Run(sample, n);
    foreach (int length in new[] {0, 1, 2, n - 1, n, n + 1, n + 2, 100, 449, 1699})
        Require(full[..length].SequenceEqual(Run(sample[..length], n)), "Prefix");
    Require(Run(sample[13..], n).Skip(n).SequenceEqual(full.Skip(n + 13)), "Finite window");

    var flat = Enumerable.Repeat(Point(10), 140).ToArray();
    Require(Run(flat, n).All(double.IsNaN), "No moves");
    Require(Run(Enumerable.Repeat(Bar(120, 90, 100), 140).ToArray(), n).All(double.IsNaN), "Wicks, no moves");
    flat[0] = Bar(1000, -1000, 9);
    var outside = Run(flat, n);
    Require(outside[n] == 0 && double.IsNaN(outside[n + 1]), "True zero and preceding extremes");
    flat[0] = Point(10);
    flat[40] = Point(20);
    var pulse = Run(flat, n);
    Require(pulse[40] == 1 && pulse[41] == .5 && pulse[40 + n] == 0 && double.IsNaN(pulse[41 + n]), "Pulse");

    var wick = Enumerable.Range(0, 160).Select(i => Bar(i == 40 ? 200 : 92, 90, 90 + i % 2, i)).ToArray();
    var y = Run(wick, n);
    Require(y[39] == 2.0 / n && y[40] == 110.0 / n && y[39 + n] > 1 && y[40 + n] == y[39], "Wick expiration");
    var up = Enumerable.Range(0, 120).Select(i => Point(i)).ToArray();
    var down = up.Reverse().ToArray();
    Require(Run(up, n).Skip(n).All(v => v == (n - 1.0) / n) && Run(up, n).SequenceEqual(Run(down, n)), "Direction");
    foreach (var bad in new[] {Bar(double.NaN,90,90), Bar(92,double.NaN,90), Bar(90,92,90),
        Bar(double.PositiveInfinity,90,90), Bar(92,90,double.NaN), Bar(92,90,double.NegativeInfinity)})
    {
        var series = (IDataBar[])wick.Clone();
        series[40] = bad;
        var gap = Run(series, n);
        for (int i = 0; i < gap.Length; ++i)
            Require(i >= 40 && i < 40 + n + (double.IsFinite(bad.Close) ? 0 : 1)
                ? double.IsNaN(gap[i]) : gap[i].Equals(y[i]), $"Gap recovery N={n}, i={i}");
    }
    foreach (double m in new[] {double.MaxValue, 1e308, double.Epsilon})
    {
        var extreme = Enumerable.Range(0, 128).Select(i => Bar(m, -m, i % 2 == 0 ? m : -m)).ToArray();
        Require(Run(extreme, n).Skip(n).All(x => Math.Abs(x - 1.0 / n) < 1e-15), "Unscaled overflow or underflow");
    }
    var shrink = Enumerable.Range(0, 121).Select(i => i == 0 ? Point(1e120) : Point((i % 2) * 1e-120)).ToArray();
    Require(Math.Abs(Run(shrink, n)[n + 1] - 1.0 / n) < 1e-15, "Large expired move");
}
Require(Run(sample, 9).SequenceEqual(Run(sample, 10)), "Minimum");
Require(Run(sample, 31).SequenceEqual(Run(sample, 30)), "Maximum");
if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var day = doc.RootElement.GetProperty("Src").EnumerateArray().Select((b, i) =>
        Bar(b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), i)).ToArray();
    Require(day.Length == 1440, "Day length");
    for (int n = 10; n <= 30; ++n) Verify(day, n);
    Require(Run(day, 10)[521] > 1, "Real range with long wicks");
}
Console.WriteLine($"VHF: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public IDataBar[] Data = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Data : throw new NotSupportedException(m?.Name);
}
