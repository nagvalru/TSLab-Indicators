using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var block = new SilverSen();
int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}
IList<double> Run(int p, double k, double[] highs, double[] lows)
{
    feed.High = highs;
    feed.Low = lows;
    block.SSPeriod = p;
    block.SSK = k;
    return block.Execute(source);
}

double[] Expected(int p, double k, double[] highs, double[] lows)
{
    var y = new double[highs.Length];
    for (int i = p; i < y.Length; i++)
    {
        double high = highs[i], low = lows[i];
        for (int j = i + 1 - p; j < i; j++)
        {
            high = Math.Max(high, highs[j]);
            low = Math.Min(low, lows[j]);
        }
        y[i] = low + (high - low) * k * .01;
    }
    return y;
}

Check(block.SSPeriod == 26 && block.SSK == 73.4, "defaults");
Check(typeof(SilverSen).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 2, "parameter count");
var percent = typeof(SilverSen).GetProperty(nameof(SilverSen.SSK))!.GetCustomAttribute<HandlerParameter>()!;
var period = typeof(SilverSen).GetProperty(nameof(SilverSen.SSPeriod))!.GetCustomAttribute<HandlerParameter>()!;
Check(percent.Default == "73.4" && percent.Min == "50" && percent.Max == "100" && percent.Step == "1", "percentage range");
Check(period.Default == "26" && period.Min == "2" && period.Max == "20" && period.Step == "2", "period range");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
var flat = Enumerable.Repeat(100d, 53).ToArray();
feed.High = Enumerable.Repeat(200d, 53).ToArray();
feed.Low = flat;
var atDefault = block.Execute(source);
Check(atDefault.Take(26).All(x=>x==0) && atDefault[26]==173.4,"73.4 must survive, first value on bar 27");
Check(Run(26,73,(double[])feed.High,flat)[26]==173 && Run(26,74,(double[])feed.High,flat)[26]==174,"no silent rounding");
Check(Run(26,73.4,flat,flat).Skip(26).All(x=>x==100),"flat");
Check(Run(2,50,[300,120,110],[1,100,100]).SequenceEqual([0d,0d,110d]),"first high expired");
Check(Run(2,100,[98,123,136],[60,84,104])[2]==136,"current high");
Check(Run(2,50,[-3,-4,-1],[-7,-6,-2])[2]==-3.5,"negative");
Check(Run(int.MaxValue,73.4,flat,flat).All(x=>x==0),"short");
foreach (int p in new[] {0,-1,int.MinValue})
{
    try { Run(p, 73.4, flat, flat); throw new Exception("invalid period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Check(Run(2,50,[1,double.NaN,8,9],[0,2,4,5])[2]==5, "earlier missing high");
Check(double.IsNaN(Run(2,50,[1,7,double.NaN],[0,2,4])[2]), "current missing high");
Check(double.IsNaN(Run(2,50,[1,7,9],[0,2,double.NaN])[2]), "current missing low");
Check(Run(2,50,[1,7,9],[0,double.NaN,5])[2]==7, "earlier missing low");
foreach (int p in new[] {1, 2, 20, 26, 127, 128, 129, 199, 200, 201})
{
    double[] highs = Enumerable.Range(0, 2048).Select(i => (double)(2048-i)).ToArray();
    double[] lows = Enumerable.Range(0, 2048).Select(i => (double)(i-2048)).ToArray();
    Check(Run(p,73.4,highs,lows).SequenceEqual(Expected(p,73.4,highs,lows)), "queue wraps");
}
var random = new Random(30);
double[] centers = Enumerable.Range(0, 401).Select(i => i switch
{
    < 6 => 0d, 6 => -500d, 12 => 500d, < 70 => 100d,
    145 => 0d, 200 => 2000d, _ => random.NextDouble() * 200 - 100
}).ToArray();
var h = centers.Select((x, i) => x + i % 4).ToArray();
var l = centers.Select((x, i) => x - i % 5).ToArray();
for (int p = 2; p <= 20; p += 2)
for (int k = 50; k <= 100; ++k)
    Check(Run(p,k,h,l).SequenceEqual(Expected(p,k,h,l)), "period grid");

foreach (var (p,k) in new[] {(26,73.4),(2,50d),(2,100d),(10,73d),(20,74d),(50,73.4),(100,73.4),(200,73.4)})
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
