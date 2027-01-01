using System.Numerics;
using TSLabIndicators;

var block = new EhlersAutocorrelationPeriodogram();
int cases = 0, checkedBars = 0;
void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}
Require(block.MinPeriod == 10 && block.MaxPeriod == 48, "defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
foreach (var (a,b) in new[]{ (1,48), (0,1), (12,12), (18,3), (2,-1) })
{
    block.MinPeriod=a; block.MaxPeriod=b;
    try { block.Execute(new double[101]); throw new Exception("bad range"); }
    catch (ArgumentOutOfRangeException) { }
}

IList<double> Check(double[] x, int lo=10, int hi=48)
{
    block.MinPeriod = lo;
    block.MaxPeriod = hi;
    var copy = x.ToArray();
    var y = block.Execute(x);
    Require(copy.SequenceEqual(x) && y.Count == x.Length, "length or input");
    Require(y.Take((int)Math.Min(2L * hi, y.Count)).All(double.IsNaN), "warm-up");
    for (long index=2L*hi; index<x.Length; index++)
    {
        int i = (int)index;
        double expected = Reference(x, i, lo, hi);
        Require(y[i] == expected, $"case {cases} periods {lo}..{hi} bar {i}: expected {expected}, got {y[i]}");
    }
    cases++; checkedBars+=y.Count;
    return y;
}

var wave=Enumerable.Range(0,192).Select(i=>Math.Round(3000*Math.Sin(Math.PI*i/10))).ToArray();
var regular = Check(wave);
Require(regular.Skip(96).All(x=>x==20), "known cycle");
Require(Check(wave.Select(r=>r+1e12).ToArray()).SequenceEqual(regular), "lost precision at a large offset");
Require(Check(wave.Select(r=>r*1e-16).ToArray()).SequenceEqual(regular), "small amplitude");
Require(Check(wave.Select(r=>-r).ToArray()).SequenceEqual(regular), "inverted series");
foreach (int n in new[]{0,1,2,47,48,95,96,97,128,168,192})
    Require(Check(wave[..n]).SequenceEqual(regular.Take(n)), "history changed");
Check(wave, 2, int.MaxValue);
foreach (int m in new[]{3,4,5,8,11,21,48,64})
{
    var a=Check(Enumerable.Repeat(.1,2*m+12).ToArray(),2,m);
    Require(a.Skip(2*m).All(z=>z==2),"flat");
    Check(wave[..(2*m+10)],m-1,m);
    Check(Enumerable.Range(0,2*m+12).Select(i=>i>m+1?100d:0).ToArray(),2,m);
}
var noise = new Random(442);
var values=Enumerable.Range(0,241).Select(i=>(double)noise.Next(-100,101)).ToArray();
for(int hi=3;hi<=64;hi++) Check(values[..(2*hi+6)],Math.Min(hi-1,10),hi);
for(int lo=2;lo<=20;lo++) Check(values[..107],lo,48);
var gap=wave.ToArray();
gap[90]=gap[128]=double.NaN;
Require(Check(gap).SequenceEqual(Check(gap.Select(x=>double.IsNaN(x)?0:x).ToArray())),"NaN");
var large=Enumerable.Range(0,1028).Select(i=>(double)noise.Next(-100,101)).ToArray();
Check(large,511,513);
var longRun=Enumerable.Range(0,5000).Select(i=>i<4800?1e10+noise.Next(10):wave[(i-4800)%20]).ToArray();
block.MinPeriod=10; block.MaxPeriod=48;
var yLong=block.Execute(longRun);
Require(yLong.Skip(4900).All(y=>y==20),"stale data in rolling windows");
Require(yLong.Skip(4900).SequenceEqual(block.Execute(longRun[4800..]).Skip(100)), "history dependent");
Require(block.Execute(wave).SequenceEqual(regular),"state between calculations");
Console.WriteLine($"EhlersAutocorrelationPeriodogram: {cases} reference series, {checkedBars} bars plus long and repeat checks");

static double Reference(double[] source,int end,int lo,int hi)
{
    // Independent Pearson sums in decimal, then direct complex projection.
    decimal Read(int i) => double.IsNaN(source[i])?0:(decimal)source[i];
    var coefficients = new double[hi];
    decimal scale = source.Where(double.IsFinite).All(x=>Math.Abs(x)<1e-6) ? 10000000000000000m : 1;
    for (int k=1; k<=hi; k++)
    {
        decimal sx=0,sy=0,xx=0,yy=0,xy=0;
        var ax=Read(end); var ay=Read(end-k);
        for (int i=end-hi+1;i<=end;i++)
        {
            decimal x=(Read(i)-ax)*scale,y=(Read(i-k)-ay)*scale;
            sx+=x; sy+=y; xx+=x*x; yy+=y*y; xy+=x*y;
        }
        var product=(hi*xx-sx*sx)*(hi*yy-sy*sy);
        if(product>0) coefficients[k-1]=(double)(hi*xy-sx*sy)/Math.Sqrt((double)product);
    }
    int winner=lo;
    double max=0;
    for(int p=lo;p<=hi;p++)
    {
        Complex value=Complex.Zero;
        for(int k=hi;k>0;k--) value+=coefficients[k-1]*Complex.FromPolarCoordinates(1,Math.Tau*k/p);
        double power=value.Magnitude*value.Magnitude;
        if(power-max>1e-11*Math.Max(power,1e-12)) {max=power;winner=p;}
    }
    return winner;
}
