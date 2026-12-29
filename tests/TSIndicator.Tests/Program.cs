using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new TSIndicator();
if (block.LookBackPeriod != 10) throw new Exception("Default");
var source = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)source;
int checks = 0;
IDataBar Bar(double close, double? high = null, double? low = null) =>
    new DataBar(new DateTime(2026, 12, 10), close, high ?? close, low ?? close, close, 1, 0);
IDataBar[] Series(int length, Func<int, double> f) =>
    Enumerable.Range(0, length).Select(i => Bar(f(i))).ToArray();
IList<double> Run(IDataBar[] bars, int period = 10)
{
    feed.Values = bars;
    block.LookBackPeriod = period;
    var x = block.Execute(source);
    if (x.Count != bars.Length) throw new Exception("Length");
    ++checks;
    return x;
}
void Check(double value, double expected, double tolerance = 0)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > tolerance))
        throw new Exception($"Got {value:R}, expected {expected:R}");
    ++checks;
}
void Same(IList<double> x, IList<double> y, double tolerance = 0)
{
    Check(x.Count, y.Count);
    for (int i = 0; i < x.Count; ++i) Check(x[i], y[i], tolerance);
}
// Decimal arithmetic and direct window sums, independent of the two trees.
decimal Mean(decimal[] a, int i, int length)
{
    decimal sum = 0;
    for (int j = Math.Max(0, i - length + 1); j <= i; ++j) sum += a[j];
    return sum / Math.Min(i + 1, length);
}
void Verify(IDataBar[] bars)
{
    var c = bars.Select(b => (decimal)b.Close).ToArray();
    var tr = bars.Select((b, i) => i == 0 ? (decimal)b.High - (decimal)b.Low :
        Math.Max((decimal)b.High, c[i-1]) - Math.Min((decimal)b.Low, c[i-1])).ToArray();
    var raw = new decimal[c.Length];
    var smooth = new decimal[c.Length];
    for (int n = 1; n <= 100; ++n)
    {
        var line = Run(bars, n);
        decimal atr = 0;
        for (int i = 0; i < c.Length; ++i)
        {
            atr = i <= n ? Mean(tr, i, i+1) : atr + (tr[i] - atr) / n;
            raw[i] = i < n || atr == 0 ? 0 : Math.Abs(c[i] - c[i-n]) / atr;
            smooth[i] = Mean(raw, i, 10);
            Check(line[i], (double)Mean(smooth, i, 100), 1e-9);
        }
    }
}
Same(Run([]), Array.Empty<double>());
Same(Run([Bar(1)]), new double[] { 0 });
Same(Run([Bar(1), Bar(2), Bar(2)], 1), new double[] { 0, 0.5, 5d/9 }, 1e-15);
foreach (int n in new[] { 1, 2, 10, 50, 100 })
{
    foreach (var level in new[] { 50.3, -50.3, 0, double.MaxValue, double.Epsilon })
        Same(Run(Series(512, i => level), n), new double[512]);
    var spike = Run(Series(512, i => i == 130 ? 100 : 10), n);
    if (!(spike[130] > 0)) throw new Exception("Move after zero ATR");
    for (int i = 130+n+109; i < spike.Count; ++i) Check(spike[i], 0);
    var flat = Run(Series(512, i => Math.Min(i,145)), n);
    if (!(flat[145+n+107] > 0)) throw new Exception("Last nonzero");
    for (int i = 145+n+108; i < flat.Count; ++i) Check(flat[i], 0);
    var growing = Series(512, i => Math.Max(i-140,0));
    var x = Run(growing, n);
    if (!(x[141] > 0 && x.All(v => double.IsFinite(v) && v >= 0))) throw new Exception("Restart");
    Same(x, Run(Series(512, i => -Math.Max(i-140,0)), n));
    var extremes = Series(512, i => i % 2 == 0 ? -1 : 1);
    var normal = Run(extremes, n);
    foreach (double scale in new[] { double.Epsilon, double.MaxValue, 1e308, 1e-305 })
        Same(Run(Series(512, i => extremes[i].Close * scale), n), normal, 2e-14);
    foreach (IDataBar bad in new[] { Bar(double.NaN), Bar(1, double.PositiveInfinity),
        Bar(1,1,double.NegativeInfinity), Bar(1,0,2) })
    {
        var broken = growing.ToArray();
        broken[175] = bad;
        var y = Run(broken,n);
        Check(y[175],double.NaN);
        Same(y.Skip(176).ToArray(),Run(broken[176..],n));
    }
}
var rng = new Random(199);
var data = Enumerable.Range(0, 500).Select(i =>
{
    double mid = rng.Next(-5000, 5000) / 8d;
    return Bar(mid, mid + rng.Next(5), mid - rng.Next(8));
}).ToArray();
Verify(data);
var baseline = Run(data);
for (int n = 1; n <= data.Length; ++n)
    Same(Run(data[..n]), baseline.Take(n).ToArray());
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(p =>
        Bar(p.GetProperty("close").GetDouble(), p.GetProperty("high").GetDouble(),
            p.GetProperty("low").GetDouble())).ToArray());
}
Console.WriteLine($"TSIndicator: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public IDataBar[] Values = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Values : throw new NotSupportedException(m?.Name);
}
