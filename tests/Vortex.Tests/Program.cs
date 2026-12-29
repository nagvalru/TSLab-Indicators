using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new Vortex();
if ((block.Period, block.preSmooth, block.postSmooth, block.Output) != (14,0,0,0))
    throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IDataBar Bar(double l, double h, double c) =>
    new DataBar(DateTime.UnixEpoch, l, h, l, c, 1, 0);
IList<double> Run(IDataBar[] bars, int p, int pre, int post, int output)
{
    feed.Bars = bars;
    block.Period = p; block.preSmooth = pre; block.postSmooth = post; block.Output = output;
    var result = block.Execute(security);
    if (result.Count != bars.Length) throw new Exception("Length");
    return result;
}
void Check(double x, double expected, string id, int index, int output)
{
    if (!x.Equals(expected) && (output == 2 || !double.IsFinite(x) || !double.IsFinite(expected)
        || Math.Abs(x - expected) > 1e-9))
        throw new Exception($"{id} O{output} bar {index}: {x:R} vs {expected:R}");
    checks++;
}
// Sum complete windows backwards in decimal, using the three separate
// true range candidates. Use standalone JMA for the optional filters.
void Verify(IDataBar[] input, int n, int pre, int post, string label, bool prefixes=false)
{
    int len = input.Length;
    var c = input.Select(b => double.IsFinite(b.High) && double.IsFinite(b.Low)
        && b.High >= b.Low && double.IsFinite(b.Close) ? b.Close : double.NaN).ToArray();
    IList<double> smoothed = pre == 0 ? c : new JMA {Length=pre, Phase=100}.Execute(c);
    IList<double> pos = Enumerable.Repeat(double.NaN,len).ToArray();
    IList<double> neg = pos.ToArray();
    for (int i=n; i<len; ++i)
    {
        decimal up=0, down=0;
        double range=0;
        bool valid=double.IsFinite(c[i]);
        for (int k=i; valid && k>i-n; --k)
        {
            if (!double.IsFinite(c[k-1])) { valid=false; break; }
            var b=input[k]; var previous=input[k-1];
            up+=Math.Abs((decimal)b.High-(decimal)previous.Low);
            down+=Math.Abs((decimal)b.Low-(decimal)previous.High);
            range+=Math.Max(b.High-b.Low, Math.Max(Math.Abs(b.Low-smoothed[k-1]),
                Math.Abs(b.High-smoothed[k-1])));
        }
        if (!valid) continue;
        pos[i]=range==0 ? 0 : (double)up/range;
        neg[i]=range==0 ? 0 : (double)down/range;
    }
    if (post>0)
    {
        var ma=new JMA {Length=post, Phase=100};
        pos=ma.Execute(pos);
        neg=ma.Execute(neg);
    }
    for (int o=0;o<3;o++)
    {
        var actual=Run(input,n,pre,post,o);
        for (int i=0;i<len;i++)
        {
            double wanted = o==0 ? pos[i] : o==1 ? neg[i] : double.IsNaN(pos[i])
                ? double.NaN : pos[i].CompareTo(neg[i]);
            Check(actual[i],wanted,label,i,o);
            if (prefixes)
            {
                var prefix=Run(input[..(i+1)],n,pre,post,o);
                for (int k=0;k<=i;++k)
                    if (!prefix[k].Equals(actual[k])) throw new Exception("Prefix changed");
            }
        }
    }
}

foreach (var (n,a,b,o) in new[]{(2,0,0,0),(61,0,0,0),(3,-1,0,0),(3,21,0,0),
    (3,0,-1,0),(3,0,21,0),(3,0,0,-1),(3,0,0,3)})
{
    try { Run([],n,a,b,o); throw new Exception("Invalid parameter accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
var rng=new Random(206);
var samples = Enumerable.Range(0,320).Select(i=>{
    double low=rng.Next(270,330);
    return Bar(low,low+12,low+rng.Next(13));
}).ToArray();
for (int len=0;len<=16;len++) Verify(samples[..len],14,0,0,"Short");
Verify(Enumerable.Repeat(Bar(4,4,4),240).ToArray(),14,0,0,"Flat");
Verify(Enumerable.Repeat(Bar(4,4,4),240).ToArray(),14,20,20,"Flat JMA");
Verify([Bar(10,12,11),Bar(11,14,13),Bar(9,10,9),Bar(13,15,14)],3,0,0,"First full");
var broken=samples.ToArray();
broken[0]=Bar(3,double.NaN,3);
broken[102]=Bar(double.NaN,20,8);
broken[109]=Bar(5,9,double.NaN);
broken[218]=Bar(20,19,19);
broken[219]=Bar(20,double.PositiveInfinity,20);
Verify(broken,3,10,10,"Gaps",true);
Verify(samples,60,20,20,"Max",true);
Verify(samples,14,0,0,"Standard",true);
foreach (int n in new[]{3,14,50,60})
foreach (int pre in new[]{0,1,10,20})
foreach (int post in new[]{0,1,10,20})
    Verify(broken,n,pre,post,"Recovery");
for (int a=0;a<=20;a++)
for (int b=0;b<=20;b++)
    Verify(samples,14,a,b,"Smoothing");
foreach (int n in Enumerable.Range(3,58)) Verify(samples,n,0,0,"Unsmoothed");
foreach (double difference in new[]{0.0,1e-9,-1e-9})
{
    var bars=new[]{Bar(50000.1,50002.2,50001),Bar(50000.5,50002.8,50001),
        Bar(50000.2,50002.3,50001),Bar(50000.1,50002.2+difference,50001)};
    Check(Run(bars,3,0,0,2)[3],Math.Sign(difference),"Close comparison",3,2);
}
int real=0;
if (args.Length>0)
{
    using var data=JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars=data.RootElement.GetProperty("Src").EnumerateArray().Select(b=>
        Bar(b.GetProperty("low").GetDouble(),b.GetProperty("high").GetDouble(),
            b.GetProperty("close").GetDouble())).ToArray();
    real=bars.Length;
    foreach (int n in Enumerable.Range(3,58)) Verify(bars,n,0,0,"Real");
    foreach (int n in new[]{3,14,50,60})
    foreach (int a in new[]{0,1,10,20})
    foreach (int b in new[]{0,1,10,20}) Verify(bars,n,a,b,"Real JMA");
    if (args.Length>1)
    {
        using var oracle=JsonDocument.Parse(File.ReadAllBytes(args[1]));
        int equal=0;
        for (int n=3;n<=60;n++)
        {
            var reference=oracle.RootElement.GetProperty(n.ToString());
            for (int o=0;o<3;o++)
            {
                var actual=Run(bars,n,0,0,o);
                int i=0;
                foreach (var item in reference[o].EnumerateArray())
                {
                    double y=item.ValueKind==JsonValueKind.Null ? double.NaN : item.GetDouble();
                    Check(actual[i],y,"Integer sums",i,o);
                    if (o==2 && y==0) equal++;
                    i++;
                }
                if (i!=real) throw new Exception("Reference length");
            }
        }
        Console.WriteLine($"58 periods, {equal} exact ties");
    }
}
Console.WriteLine($"Vortex passed {checks} values, real bars {real}.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
