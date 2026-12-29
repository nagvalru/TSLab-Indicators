using System.Reflection;
using System.Text.Json;
using System.IO.Compression;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new VKWBandsIBS();
if ((block.Per, block.RangePeriod, block.SmoothPeriod, block.Output) != (5,25,3,3))
    throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IDataBar Bar(double l, double h, double c) =>
    new DataBar(DateTime.UnixEpoch, l, h, l, c, 1, 0);
IList<double> Run(IDataBar[] bars, int p, int r, int m, int output)
{
    feed.Bars = bars;
    block.Per = p; block.RangePeriod = r; block.SmoothPeriod = m; block.Output = output;
    var result = block.Execute(security);
    if (result.Count != bars.Length) throw new Exception("Length");
    return result;
}
void Check(double x, double expected, string id, int index, int output)
{
    if (!x.Equals(expected) && (output == 3 || !double.IsFinite(x) || !double.IsFinite(expected)
        || x < 0 || x > 100 || Math.Abs(x - expected) > 1e-9))
        throw new Exception($"{id} O{output} bar {index}: {x:R} vs {expected:R}");
    checks++;
}
// For one-hundred-point bars the close IS the percentage. Use direct decimal
// windows independent of IBS, the extremum cache and the production smoother.
void Test(int[] prices, int p, int r, int m, bool prefixes = false)
{
    var bars = prices.Select(c => Bar(0,100,c)).ToArray();
    decimal[] hs = new decimal[bars.Length], ls = new decimal[bars.Length];
    decimal[] center = new decimal[bars.Length], top = new decimal[bars.Length], bottom = new decimal[bars.Length];
    var signals = new decimal[bars.Length];
    for (int i = 0; i < bars.Length; i++)
    {
        center[i] = prices[Math.Max(0,i+1-p)..(i+1)].Average(b => b * 2520m);
        var win = center[Math.Max(0,i+1-r)..(i+1)];
        hs[i] = win.Max(); ls[i] = win.Min();
        top[i] = hs[Math.Max(0,i+1-m)..(i+1)].Average();
        bottom[i] = ls[Math.Max(0,i+1-m)..(i+1)].Average();
        if (i > 0) signals[i] =
            center[i - 1] < bottom[i - 1] && center[i] > bottom[i] ? 2 :
            center[i - 1] > top[i - 1] && center[i] < top[i] ? -2 : 0;
    }
    int output = 0;
    foreach (var expected in new[] { center, top, bottom, signals })
    {
        var actual = Run(bars,p,r,m,output);
        for (int i = 0; i < expected.Length; i++)
        {
            Check(actual[i], (double)(output == 3 ? expected[i] : expected[i] / 2520m), $"{p}/{r}/{m}", i, output);
            if (prefixes)
            {
                var history = Run(bars[..(i+1)],p,r,m,output);
                for (int j = 0; j <= i; j++)
                    if (history[j] != actual[j]) throw new Exception("History changed");
            }
        }
        output++;
    }
}
foreach (int p in new[] {1,5,10})
foreach (int r in new[] {5,25,50})
foreach (int m in Enumerable.Range(1,10))
{
    Test([],p,r,m);
    Test([50,100,50,0],p,r,m,true);
    Test([50,50,50,50,80,80,70,20,30,30,20,20,40,100,5,60,55,50,5,5,5,5],p,r,m,true);
    Test(Enumerable.Range(0,359).Select(i => (i*i*31+17*i+7)%101).ToArray(),p,r,m);
}
var flat = Enumerable.Repeat(Bar(7,7,7),120).ToArray();
var sample = Enumerable.Range(0,300).Select(i=>Bar(0,100,(i*17)%101)).ToArray();
foreach (var value in new IDataBar[] { null!, Bar(0,1,double.NaN),Bar(1,2,3),Bar(1,double.PositiveInfinity,2) })
{
    var gap = sample.Concat(new[]{value}).Concat(sample).ToArray();
    foreach (int output in Enumerable.Range(0,4))
    {
        var flatLine = Run(flat,5,25,4,output);
        if (!flatLine.All(x=>x==(output==3 ? 0 : 50))) throw new Exception("Single-price bar");
        var expected = Run(sample,5,25,4,output);
        var actual = Run(gap,5,25,4,output);
        if (!double.IsNaN(actual[sample.Length]) || !actual.Skip(sample.Length+1).SequenceEqual(expected))
            throw new Exception("Recovery");
    }
}
foreach (var (p,r,m,o) in new[]{(0,5,1,1),(11,5,1,1),(1,4,1,1),(1,51,1,1),
                                (1,5,0,1),(1,5,11,1),(1,5,1,-1),(1,5,1,4)})
{
    try { Run(flat,p,r,m,o); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
var spike = new[]{50d,50,50,50,50,100,100,100,69}.Select(c=>Bar(0,100,c)).ToArray();
Check(Run(spike,1,25,3,3)[^1],0,"Touch",8,3);
spike[7] = Bar(0,100,99.99999999999);
Check(Run(spike,1,25,3,3)[7],-2,"Small crossing",7,3);
int real = 0;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(p =>
        Bar(p.GetProperty("low").GetDouble(),p.GetProperty("high").GetDouble(),p.GetProperty("close").GetDouble())).ToArray();
    real = bars.Length;
    foreach (var (p,r,m,id) in new[]{(5,25,3,"TestA"),(1,5,1,"TestB"),(10,50,10,"TestC"),
                                     (5,25,1,"TestD"),(1,25,3,"TestE"),(5,25,4,"TestF")})
    {
        for (int output = 0; output < 3; output++)
        {
            string key = id + (output==0 ? "IBS" : (output==1 ? "Top" : "Bottom") + (m>1 ? "Mean" : ""));
            var y = Run(bars,p,r,m,output);
            var expected = data.RootElement.GetProperty(key);
            for (int i=0; i<real; ++i) Check(y[i],expected[i].GetDouble(),id,i,output);
        }
    }
    if (args.Length > 1)
    {
        // Independent, exact rational reference encoded as little-endian arrays.
        using var archive = ZipFile.OpenRead(args[1]);
        int up = 0, down = 0;
        for (int p=1; p<=10; ++p)
        {
            using var center = new BinaryReader(archive.GetEntry($"P{p}.bin")!.Open());
            var line = Run(bars,p,25,3,0);
            for (int i=0;i<real;i++) Check(line[i],center.ReadDouble(),"IBS",i,0);
            for (int r=5; r<=50; ++r)
            {
                using var rd = new BinaryReader(archive.GetEntry($"P{p}R{r}.bin")!.Open());
                for (int m=1; m<=10; ++m)
                for (int o=1; o<=3; ++o)
                {
                    var y = Run(bars,p,r,m,o);
                    string name = $"{p}/{r}/{m}";
                    for (int i=0; i<real; ++i)
                    {
                        Check(y[i],o==3 ? rd.ReadSByte() : rd.ReadDouble(),name,i,o);
                        if (o==3) { if(y[i]==2) up++; if(y[i]==-2) down++; }
                    }
                }
            }
        }
        Console.WriteLine($"4600 combinations: +2 {up}, -2 {down}");
    }
}
Console.WriteLine($"VKWBandsIBS passed {checks} values, real bars {real}.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
