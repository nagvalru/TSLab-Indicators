using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new vTrend();
if (block.Length != 10 || block.Histogram) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IDataBar Bar(double l, double h, double c = 1) =>
    new DataBar(DateTime.UnixEpoch, l, h, l, c, 1, 0);
IList<double> Run(IDataBar[] bars, int p, bool hist)
{
    feed.Bars = bars;
    block.Length = p; block.Histogram = hist;
    var result = block.Execute(security);
    if (result.Count != bars.Length) throw new Exception("Length");
    return result;
}
void Check(double x, double expected, string id, int i)
{
    if (!x.Equals(expected)) throw new Exception($"{id} bar {i}: {x:R} vs {expected:R}");
    checks++;
}
// Rescan every window independently of the queue algorithm.
// The test quotes have exact decimal representations.
void Verify(IDataBar[] data, int p)
{
    var m = Run(data, p, false);
    var s = Run(data, p, true);
    int sign = 0;
    decimal? prev = null;
    for (int i = 0; i < data.Length; ++i)
    {
        double hi = double.NegativeInfinity, lo = double.PositiveInfinity;
        bool valid = true;
        for (int j = i; j >= Math.Max(0, i - p + 1); --j)
        {
            var b = data[j];
            if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) || b.Low > b.High)
                valid = false;
            hi = Math.Max(hi, b.High);
            lo = Math.Min(lo, b.Low);
        }
        if (!valid)
        {
            Check(m[i], double.NaN, $"Gap level {p}", i);
            Check(s[i], double.NaN, $"Gap sign {p}", i);
            prev = null;
            sign = 0;
            continue;
        }
        decimal sum = (decimal)hi + (decimal)lo;
        if (prev.HasValue && sum != prev.Value) sign = sum.CompareTo(prev.Value);
        Check(m[i], (double)(sum / 2m), "Midpoint " + p, i);
        Check(s[i], sign, "State " + p, i);
        prev = sum;
    }
}

foreach (int p in new[] {2, 31})
{
    try { Run([], p, false); throw new Exception("Invalid length accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
IDataBar[] eq = [Bar(.1,.2), Bar(0,.3), Bar(0,.3000000001), Bar(0,.3), Bar(0,.3), Bar(0,.3)];
var line = Run(eq, 3, false);
Check(line[0], .15, "Exact", 0);
Check(line[1], .15, "Exact", 1);
if (!Run(eq, 3, true).SequenceEqual(new double[]{0,0,1,1,1,-1}))
    throw new Exception("Equal or near-equal sums");
IDataBar[] plateau = [Bar(1,9), Bar(2,11), Bar(2,10), Bar(0,12), Bar(2,8)];
if (!Run(plateau, 3, true).SequenceEqual(new double[]{0,1,1,1,1}))
    throw new Exception("Retain direction on a flat line");
var rng = new Random(207);
var quotes = Enumerable.Range(0, 2048).Select(i =>
{
    double low = rng.Next(-10000, 10000) / 10.0;
    return Bar(low, Math.Round(low + rng.Next(0, 65) / 10.0, 1), i == 500 ? double.NaN : low);
}).ToArray();
var flat = Enumerable.Repeat(Bar(12,12), 105).ToArray();
var higher = Enumerable.Range(0,125).Select(i=>Bar(i,i+3)).ToArray();
var lower = higher.Reverse().ToArray();
var missing = quotes.ToArray();
missing[13] = Bar(1, double.NaN);
missing[32] = Bar(double.NaN, 15);
missing[41] = Bar(7, 2);
missing[600] = Bar(3, double.PositiveInfinity);
missing[900] = Bar(double.NegativeInfinity, 4);
for (int p = 3; p <= 30; p++)
{
    foreach (var bars in new IDataBar[][]{[],eq,plateau,flat,higher,lower,quotes,missing})
        Verify(bars,p);
    foreach (int k in new[]{1,p-1,p,p+1,60,101}) Verify(quotes[..k],p);
    foreach (bool mode in new[]{false,true})
    {
        var prefix = Run(quotes[..149],p,mode);
        if (!prefix.SequenceEqual(Run(quotes,p,mode).Take(149))) throw new Exception("Prefix");
    }
}
foreach (double price in new[] {double.MaxValue, -double.MaxValue, 0, 0.15, 1e-28, 1e-30})
    Check(Run([Bar(price,price)],10,false)[0],price,"Flat",0);
var near = Math.BitIncrement(100.0);
if (!Run([Bar(100,100),Bar(near,near),Bar(near,near),Bar(near,near)],3,true)
    .SequenceEqual(new double[]{0,0,0,1})) throw new Exception("Very small change");
int real = 0;
foreach (string file in args)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(file));
    var data = json.RootElement.GetProperty("Src").EnumerateArray().Select(q =>
        Bar(q.GetProperty("low").GetDouble(),q.GetProperty("high").GetDouble(),
            q.GetProperty("close").GetDouble())).ToArray();
    for(int p = 3; p <= 30; ++p) Verify(data,p);
    real += data.Length;
}
Console.WriteLine($"vTrend passed {checks} values, real bars {real}.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
