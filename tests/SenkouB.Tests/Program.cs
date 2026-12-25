using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var block = new SenkouB();
int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}
IList<double> Run(int p, int k, double[] highs, double[] lows)
{
    feed.High = highs;
    feed.Low = lows;
    block.MaxPeriod = p;
    block.KijunPeriod = k;
    return block.Execute(source);
}

// Scan each window directly as it becomes available, then project its
// value to the bar where the original indicator first displays it.
double[] Expected(int p, int k, double[] highs, double[] lows)
{
    double Mid(int end, int period)
    {
        double high = double.NegativeInfinity, low = double.PositiveInfinity;
        for (int j = Math.Max(0, end + 1 - period); j <= end; j++)
        {
            high = Math.Max(high, highs[j]);
            low = Math.Min(low, lows[j]);
        }
        return (high + low) / 2;
    }
    var y = new double[highs.Length];
    for (int i = 0; i < y.Length; i++)
        if (i >= (long)p + k) y[i] = Mid(i - k, p);
    return y;
}

Check(block.KijunPeriod == 26 && block.MaxPeriod == 52, "defaults");
Check(typeof(SenkouB).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 2, "parameter count");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
var flat = Enumerable.Repeat(100d, 79).ToArray();
Check(Run(52, 26, flat, flat).SequenceEqual(new double[78].Append(100)), "first point at bar 79");
Check(Run(52, int.MaxValue, flat, flat).All(x => x == 0), "shift does not overflow");
Check(Run(int.MaxValue, 26, flat, flat).All(x => x == 0), "period does not overflow");
var rising = Enumerable.Range(1, 80).Select(x => (double)x).ToArray();
Check(Run(52, 26, rising, rising).Skip(77).SequenceEqual(new[] {0d, 27.5, 28.5}), "first source window is 2..53");
foreach (var (p,k) in new[] {(0,5), (-1,26), (3,0), (9,int.MinValue)})
{
    try { Run(p, k, flat, flat); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
var random = new Random(26);
double[] centers = Enumerable.Range(0, 401).Select(i => i switch
{
    < 6 => 0d, 6 => -500d, 12 => 500d, < 70 => 100d,
    145 => 0d, 200 => 2000d, _ => random.NextDouble() * 200 - 100
}).ToArray();
var h = centers.Select((x, i) => x + i % 4).ToArray();
var l = centers.Select((x, i) => x - i % 5).ToArray();
for (int p = 25; p <= 255; ++p)
for (int k = 5; k <= 52; ++k)
    Check(Run(p,k,h,l).SequenceEqual(Expected(p,k,h,l)), "period grid");

foreach (var (p,k) in new[] {(1,1),(25,5),(52,26),(25,52),(52,52),(255,52),(100,50),(200,26)})
{
    var expected = Expected(p,k,h,l);
    for (int n = 0; n <= h.Length; n++)
    {
        double[] a = h[..n], b = l[..n];
        var y = Run(p,k,a,b);
        Check(y.SequenceEqual(expected.Take(n)), "prefix");
        Check(a.SequenceEqual(h.Take(n)) && b.SequenceEqual(l.Take(n)), "input unchanged");
        if (n == 0) continue;
        a[^1] += 10000;
        Check(y.SequenceEqual(Run(p,k,a,b)), "last bar cannot change visible values");
        if (n > p + k)
        {
            a[n - k - 1] += 5000;
            var corrected = Run(p,k,a,b);
            Check(corrected.Take(n - 1).SequenceEqual(y.Take(n - 1)) &&
                  corrected[^1] != y[^1], "revised high appears after shift");
        }
    }
}

if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    foreach (var s in samples)
        Check(Run(s.Z, s.K, s.Bars.Select(b => b[1]).ToArray(), s.Bars.Select(b => b[2]).ToArray()).SequenceEqual(s.Y), s.Key);
    Console.WriteLine($"{samples.Length} original cases, {samples.Sum(s => s.Y.Length)} exact values");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, int Z, int K, double[][] Bars, double[] Y);
public class Stub : DispatchProxy
{
    public IList<double> High = Array.Empty<double>();
    public IList<double> Low = Array.Empty<double>();
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name switch
        {
            "get_HighPrices" => High,
            "get_LowPrices" => Low,
            _ => throw new NotSupportedException(m?.Name)
        };
}
