using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var defaults = new NoiseFilteredStochastic();
if ((defaults.Kperiod, defaults.Slowing, defaults.Dperiod, defaults.NoiseFilter, defaults.postSmooth,
        defaults.SignalLine, defaults.UseCloses) != (10, 3, 3, 0, 2, false, false))
    throw new Exception("Defaults");

var band = Enumerable.Repeat(102d,9).ToArray();
var lo = Enumerable.Repeat(100d,9).ToArray();
double[] Test(double[] h,double[] l,double[] c,int k=1,int s=1,int d=1,int f=0,int j=2,bool signal=false,bool useC=false,double tick=1d)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var bars = (Prices)instrument;
    bars.H = h;
    bars.L = l;
    bars.C = c;
    bars.Tick = tick;
    var block = new NoiseFilteredStochastic
    {
        Kperiod = k, Slowing = s, Dperiod = d, NoiseFilter = f, postSmooth = j,
        SignalLine = signal, UseCloses = useC
    };
    return block.Execute(instrument).ToArray();
}
var checks = 0;
double max = 0;
void Check(double value, double expected, double tolerance=0)
{
    checks++;
    if (double.IsNaN(value) && double.IsNaN(expected)) return;
    if (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Check {checks} {value:R} vs {expected:R}");
    max = Math.Max(max, Math.Abs(value - expected));
}
Check(Test([],[],[]).Length,0);
foreach (int f in new[]{0,1,2,10,500})
{
    foreach (var x in Test(band,lo,band,f:f)) Check(x,f<=2?100:50+100d/f);
    foreach (var x in Test(band,lo,lo,f:f)) Check(x,f<=2?0:50-100d/f);
    foreach (var x in Test(band,lo,band,f:f,useC:true)) Check(x,50);
}
Check(Test([double.MaxValue],[-double.MaxValue],[0d])[0],50);
Check(Test([double.MaxValue],[-double.MaxValue],[double.MaxValue],tick:double.MaxValue,f:10)[0],60);
Check(Test([double.Epsilon],[0d],[double.Epsilon],tick:double.Epsilon,f:10)[0],55);
foreach (var sig in new[]{false,true})
foreach (int j in Enumerable.Range(0,16))
{
    var zeros = Enumerable.Repeat(100d,512).ToArray();
    foreach (var x in Test(zeros,zeros,zeros,10,3,3,0,j,sig)) Check(x,50);
    var broken = new[]{101d,102d,double.NaN,100d,100d};
    double[] gap=Test(band[..5],lo[..5],broken,10,3,3,0,j,sig);
    Check(gap[2],double.NaN);
    Check(gap[3],0);
    Check(gap[4],0);
}

// A separate decimal reference uses direct slices and centred padding.
var high = new double[151]; var low = new double[151]; var close = new double[151];
for(int i=0;i<close.Length;i++)
{
    close[i] = 100 + ((i*11)%23) / 8d;
    high[i] = close[i]+(i%3)*0.125;
    low[i] = close[i]-(i%7)*0.125;
}
var cases = 0;
foreach(bool useC in new[]{true,false})
foreach((int k,int s,int d) in new[]{(10,3,3),(30,1,50),(5,50,1),(1,1,1),(2,5,12),(30,50,50)})
foreach(int filter in new[]{0,10,20,500})
{
    var hh = useC ? close : high;
    var ll = useC ? close : low;
    var q=new decimal[close.Length];
    var signal=new decimal[close.Length];
    for(int i=0;i<close.Length;i++)
    {
        int begin=Math.Max(0,i-s+1);
        decimal upper=0,lower=0,price=0;
        for(int z=begin;z<=i;z++)
        {
            int from=Math.Max(0,z-k+1);
            upper+=(decimal)hh[from..(z+1)].Max();
            lower+=(decimal)ll[from..(z+1)].Min();
            price+=(decimal)close[z];
        }
        decimal pad=Math.Max(0,0.125m*filter*(i+1-begin)-(upper-lower))/2;
        lower-=pad;upper+=pad;
        q[i]=upper==lower?50:100m*(price-lower)/(upper-lower);
        signal[i]=q[Math.Max(0,i-d+1)..(i+1)].Average();
    }
    foreach(bool sig in new[]{true,false})
    {
        var y=Test(high,low,close,k,s,d,filter,0,sig,useC,0.125);
        for(int i=0;i<close.Length;i++)Check(y[i],(double)(sig?signal[i]:q[i]),1e-12);
        cases++;
        var smooth=Test(high,low,close,k,s,d,filter,2,sig,useC,0.125);
        foreach (var cut in new[]{1,4,50,61,62,63,100,150})
        {
            var z=Test(high[..cut],low[..cut],close[..cut],k,s,d,filter,2,sig,useC,0.125);
            for(int i=0;i<cut;i++)Check(z[i],smooth[i]);
        }
    }
}
var flip = new double[]{100,102,100,102,102,102,100,100,102};
var flip1 = Test(band,lo,flip,d:1);
var flip3 = Test(band,lo,flip,d:3);
for(int i=0;i<flip.Length;i++) Check(flip3[i],flip1[i]);

foreach (int k in Enumerable.Range(1,30))
foreach (bool useCloses in new[] {true,false})
{
    var a = Test(high,low,close,k,3,1,500,2,false,useCloses,0.125);
    var b = Test(high,low,close,k,3,50,500,2,false,useCloses,0.125);
    var c = Test(high,low,close,k,3,1,500,2,true,useCloses,0.125);
    for (int i = 0; i < a.Length; i++)
    {
        Check(a[i], b[i]);
        Check(a[i], c[i]);
    }
}
foreach (int p in Enumerable.Range(1,50))
foreach (int f in Enumerable.Range(0,51).Select(n => n * 10))
{
    var y = Test(band,lo,band,1,p,p,f,2,true);
    foreach (var x in y) Check(x, f <= 2 ? 100 : 50+100d/f, 2e-14);
}
foreach (var bad in new Action[] {
    () => Test(band,lo,lo,k:0), () => Test(band,lo,lo,k:31),
    () => Test(band,lo,lo,d:0), () => Test(band,lo,lo,d:51),
    () => Test(band,lo,lo,s:0), () => Test(band,lo,lo,s:51),
    () => Test(band,lo,lo,f:-1), () => Test(band,lo,lo,f:501),
    () => Test(band,lo,lo,j:-1), () => Test(band,lo,lo,j:16),
    () => Test(band,lo,lo,f:10,tick:0), () => Test(band,lo,lo,f:10,tick:double.NaN)
}) {
    try { bad(); throw new Exception("Expected an invalid parameter"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Console.WriteLine($"Noise-Filtered Stochastic passed {checks} checks, {cases} decimal cases. Maximum difference {max:R}.");

public class Prices : DispatchProxy
{
    public double Tick;
    public double[] H = [], L = [], C = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => H,
        "get_LowPrices" => L,
        "get_ClosePrices" => C,
        "get_Tick" => Tick,
        _ => throw new NotSupportedException(m?.Name)
    };
}
