using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-8)
    => Require(Math.Abs(a-b) <= eps, $"Expected {b:R}, got {a:R}");

// Build the independent impulse response in decimal. Each index counts
// backwards from the current bar. Convolve both pairs of weighted kernels
// once, then use a single dot product for each expected output.
static decimal[] Kernel(int p)
{
    int h=p/2, q=(int)Math.Round(Math.Sqrt(p));
    var coefficients=new decimal[p+q-1];
    static decimal Weight(int n,int j) => j>=n ? 0 : 2m*(n-j)/(n*(n+1m));
    for (int j=0;j<p;++j)
        for (int k=0;k<q;++k)
            coefficients[j+k]+=(2*Weight(h,j)-Weight(p,j))*Weight(q,k);
    return coefficients;
}

var block = new AcceleratedHullMA();
Require(block.Period==20,"default");
var flat=Enumerable.Repeat(50000d,801).ToArray();
var result=block.Execute(flat);
Require(result.Take(45).All(double.IsNaN) && result.Skip(45).All(z=>z==50000),"flat");
var rng=new Random(7406);
var samples=Enumerable.Range(0,801).Select(i=>30*Math.Sin(i/23d)+rng.NextDouble()+50000).ToArray();
var impulse=Enumerable.Range(0,801).Select(i=>i==420?1d:0d).ToArray();
var step=Enumerable.Range(0,801).Select(i=>i<511?-911d:287d).ToArray();
int prefixes=0, compared=0;
foreach(int n in new[]{2,3,4,5,6,7,9,10,11,15,20,25,30,35,40,45,50,55,60,65,70,75,80,85,90,95,100,200})
{
    var t=new AcceleratedHullMA{Period=n};
    var one=Kernel(n);var two=Kernel(2*n);
    var weights=two.Select((v,i)=>(i<one.Length?2*one[i]:0)-v).ToArray();
    int first=weights.Length;
    foreach(var x in new[]{samples,step,flat,impulse})
    {
        var before=x.ToArray();
        var y=t.Execute(x);
        Require(y.Count==x.Length && y.Take(first).All(double.IsNaN),"early value");
        Require(x.SequenceEqual(before),"input mutated");
        var data=x.Select(z=>(decimal)z).ToArray();
        for(int i=first;i<x.Length;i++)
        {
            decimal expected=0;
            for(int j=0;j<weights.Length;++j) expected+=weights[j]*data[i-j];
            Near(y[i],(double)expected);
            compared++;
        }
    }
    var full=t.Execute(samples);
    foreach(var len in Enumerable.Range(0,first+4).Concat(new[]{510,512,513,604,801}))
    {
        Require(t.Execute(samples[..len]).SequenceEqual(full.Take(len)),"prefix");
        prefixes++;
    }
    var correction=samples.ToArray();correction[2*n]+=10;
    Require(t.Execute(correction).Take(2*n).SequenceEqual(full.Take(2*n)),"future price leaked");
    correction=samples.ToArray();correction[440]+=10;
    var changed=t.Execute(correction);
    Require(changed.Take(440).SequenceEqual(full.Take(440)) && changed[440]!=full[440],"correction");
    Require(changed.Skip(440+first).SequenceEqual(full.Skip(440+first)),"expired correction");
    foreach(var gap in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
    {
        var x=samples.ToArray();x[440]=gap;
        var y=t.Execute(x);
        Require(y.Take(440).SequenceEqual(full.Take(440)) && y.Skip(440).Take(first).All(double.IsNaN),"gap");
        Require(y.Skip(440+first).SequenceEqual(full.Skip(440+first)),"recovery");
    }
    Require(t.Execute(samples).SequenceEqual(full),"re-use");
}
foreach(var n in new[]{int.MinValue,-1,0,1,1000000000,int.MaxValue})
{
    var y=new AcceleratedHullMA{Period=n}.Execute(samples);
    Require(y.Count==samples.Length && y.All(double.IsNaN),"invalid/short");
}
var limit=flat.ToArray();limit[430]=double.MaxValue;
Require(double.IsNaN(block.Execute(limit)[430]) && block.Execute(limit)[475]==50000,"overflow");
Console.WriteLine($"AcceleratedHullMA OK: 28 periods, {compared} decimal kernel checks, {prefixes} prefixes, gaps, extreme inputs and corrections.");
