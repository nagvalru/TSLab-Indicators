using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var block = new TenKiHisto();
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
    block.Tenkan = p;
    block.Kijun = k;
    return block.Execute(source);
}

// Independently scan both windows, including partially available ranges.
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
        y[i] = Mid(i, p) - Mid(i, k);
    return y;
}

Check(block.Kijun == 20 && block.Tenkan == 10, "defaults");
Check(typeof(TenKiHisto).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 2, "parameter count");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
var flat = Enumerable.Repeat(100d, 53).ToArray();
Check(Run(10,20,flat,flat).All(x => x == 0), "flat");
var swing = flat.ToArray();
swing[0] = 120;
Check(Run(10,20,swing,flat).Take(10).All(x => x == 0), "warm-up");
Check(Run(10,20,swing,flat)[10] == -10 && Run(10,20,swing,flat)[20] == 0, "extreme expires");
Check(Run(15,10,swing,flat)[10] == 10, "reversed periods");
swing[0] = 80;
Check(Run(10,20,flat,swing)[10] == 10, "low changes sign");
foreach (var (p,k) in new[] {(0,5), (-1,26), (3,0), (9,int.MinValue)})
{
    try { Run(p, k, flat, flat); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
var random = new Random(29);
double[] centers = Enumerable.Range(0, 401).Select(i => i switch
{
    < 6 => 0d, 6 => -500d, 12 => 500d, < 70 => 100d,
    145 => 0d, 200 => 2000d, _ => random.NextDouble() * 200 - 100
}).ToArray();
var h = centers.Select((x, i) => x + i % 4).ToArray();
var l = centers.Select((x, i) => x - i % 5).ToArray();
for (int p = 5; p <= 15; ++p)
for (int k = 10; k <= 50; ++k)
    Check(Run(p,k,h,l).SequenceEqual(Expected(p,k,h,l)), "period grid");

foreach (var (p,k) in new[] {(10,20),(5,10),(9,26),(15,10),(10,10),(15,50),(5,50)})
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
        var adjusted = Run(p,k,a,b);
        Check(adjusted.SequenceEqual(Expected(p,k,a,b)), "revised high");
        Check(adjusted.Take(n - 1).SequenceEqual(y.Take(n - 1)), "closed bars");
        a[^1] = h[n-1];
        b[^1] -= 2000;
        Check(Run(p,k,a,b).SequenceEqual(Expected(p,k,a,b)), "revised low");
        int j = n / 2;
        a[j] += 5000;
        Check(Run(p,k,a,b).SequenceEqual(Expected(p,k,a,b)), "historical revision");
    }
}

if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    foreach (var s in samples)
        Check(Run(s.P, s.K, s.Bars.Select(b => b[1]).ToArray(), s.Bars.Select(b => b[2]).ToArray()).SequenceEqual(s.Y), s.Key);
    Console.WriteLine($"{samples.Length} original cases, {samples.Sum(s => s.Y.Length)} exact values");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, int P, int K, double[][] Bars, double[] Y);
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
