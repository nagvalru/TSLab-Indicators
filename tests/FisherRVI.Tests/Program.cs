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
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-10))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(DateTime.Today, o, h, l, c, 10, 0);
IList<double> Run(IDataBar[] bars, int p = 8)
{
    feed.Bars = bars;
    return new FisherRVI { Period = p }.Execute(source);
}

// Direct window sums, direct min/max and atanh, independent of the queues.
static double[] Expected(IDataBar[] bars, int n)
{
    int count = bars.Length;
    double[] a = new double[count], b = new double[count], r = new double[count], z = new double[count];
    var result = Enumerable.Repeat(double.NaN, count).ToArray();
    int good = 0;
    for (int i = 0; i < count; ++i)
    {
        var t = bars[i];
        if (t == null || !double.IsFinite(t.Open) || !double.IsFinite(t.Close) ||
            !double.IsFinite(t.High) || !double.IsFinite(t.Low))
        {
            good = 0;
            continue;
        }
        if (++good < 4) continue;
        for (int j = 0; j < 4; ++j)
        {
            var bar = bars[i - j];
            int weight = j == 0 || j == 3 ? 1 : 2;
            a[i] += weight * (bar.Close - bar.Open);
            b[i] += weight * (bar.High - bar.Low);
        }
        if (good < n + 3L) continue;
        double num = 0, den = 0;
        for (int j = 0; j < n; ++j)
        {
            num += a[i - j] / 6;
            den += b[i - j] / 6;
        }
        r[i] = den == 0 ? 0 : num / den;
        if (good < 2L * n + 2) continue;
        var range = r.AsSpan(i - n + 1, n);
        double lo = r[i], hi = r[i];
        foreach (double x in range) { lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
        z[i] = hi - lo <= 2e-15 * Math.Max(Math.Abs(hi),Math.Abs(lo)) ? .5 : (r[i]-lo)/(hi-lo);
        if (good >= 2L * n + 5)
            result[i] = Math.Atanh(.99 * ((z[i-3]+2*z[i-2]+3*z[i-1]+4*z[i])/5 - 1));
    }
    return result;
}

int[] periods = Enumerable.Range(4,47).Concat(new[] {51,100,200,256,257,340,341,int.MaxValue}).ToArray();
void Matrix(IDataBar[] bars)
{
    foreach (int n in periods) Compare(Run(bars,n), Expected(bars,n), $"N={n}");
}
Check(new FisherRVI().Period == 8, "default");
try { new FisherRVI().Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
var flat = Enumerable.Repeat(Bar(100,100,100,100),685).ToArray();
var rising = Enumerable.Range(0,685).Select(i=>Bar(i,i+2,i-1,i+1)).ToArray();
foreach (var data in new[] { flat, rising })
{
    Matrix(data);
    var line = Run(data);
    Check(line.Take(20).All(double.IsNaN) && line.Skip(20).All(x=>x==0), "constant ratio");
}
foreach (int n in new[]{3,2,1,0,-1,int.MinValue})
{
    try { Run(flat,n); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

var rng = new Random(156);
var sample = Enumerable.Range(0,685).Select(i=>{
    double o = 1000 + rng.Next(45);
    double c = o + rng.Next(-18,19);
    return Bar(o, Math.Max(o,c)+rng.Next(8), Math.Min(c,o)-rng.Next(8), c);
}).ToArray();
Matrix(sample);
var first = Run(sample);
var reflected = sample.Select(b=>Bar(-b.Open,-b.Low,-b.High,-b.Close)).ToArray();
Compare(Run(reflected), first.Select(x=>-x).ToArray(), "reflection");
var huge = sample.Select(b=>Bar(b.Open*1e305,b.High*1e305,b.Low*1e305,b.Close*1e305)).ToArray();
Compare(Run(huge),first,"large prices");
var shifted = sample.Select(b=>Bar(b.Open+100000,b.High+100000,b.Low+100000,b.Close+100000)).ToArray();
Compare(Run(shifted),first,"price shift");
for (int length=0; length<=sample.Length; ++length)
    Check(Run(sample[..length]).SequenceEqual(first.Take(length)), "closed bars");
var gap = sample.ToArray();
gap[35] = Bar(double.NaN,1,0,1);
gap[91] = Bar(1,double.PositiveInfinity,0,1);
gap[160] = Bar(1,1,double.NegativeInfinity,1);
gap[245] = Bar(1,1,0,double.NaN);
gap[289] = null!;
Matrix(gap);
var recovery = Run(gap);
Compare(recovery.Skip(290).ToArray(), Run(sample[290..]), "restart");
Check(double.IsNaN(recovery[309]) && double.IsFinite(recovery[310]), "first after gap");
var quiet = sample.ToArray();
Array.Copy(flat,0,quiet,133,204);
Matrix(quiet);
Check(Run(quiet)[159]==0, "transition to constant");
var shared = new FisherRVI();
feed.Bars = sample;
var prior = shared.Execute(source);
feed.Bars = flat;
Check(shared.Execute(source)[20]==0 && prior.SequenceEqual(first), "isolated runs");
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = json.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTime.Today, b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, {periods.Length} periods.");
}
Console.WriteLine($"Fisher RVI passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
