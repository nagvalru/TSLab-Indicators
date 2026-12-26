using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-8)
    => Require(Math.Abs(a-b) <= eps, $"Expected {b:R}, got {a:R}");

// Independent fit from raw decimal moments. Unlike the handler, this uses
// the uncentered normal equations for x = 1..n in chronological order.
static double Fit(double[] values, int end, int n)
{
    if (n == 1 || end < n) return values[end];
    decimal sx=0, sy=0, sxx=0, sxy=0;
    for(int k=1; k<=n; k++)
    {
        decimal y=(decimal)values[end-n+k];
        sx+=k; sy+=y; sxx+=(decimal)k*k; sxy+=k*y;
    }
    return (double)(sy/n + (n*sxy-sx*sy)/(n*sxx-sx*sx));
}

var block = new ILRS();
Require(block.Period==15,"default");
var flat=Enumerable.Repeat(50000d,801).ToArray();
var rng=new Random(7501);
var samples=Enumerable.Range(0,801).Select(i=>30*Math.Sin(i/23d)+rng.NextDouble()+50000).ToArray();
var impulse=Enumerable.Range(0,801).Select(i=>i==420?1d:0d).ToArray();
var step=Enumerable.Range(0,801).Select(i=>i<511?-911d:287d).ToArray();
var rising=Enumerable.Range(0,801).Select(i=>50_000+i*2d).ToArray();
Near(block.Execute(rising)[14],50028);
Near(block.Execute(rising)[15],50018);
Require(new ILRS{Period=3}.Execute(new double[]{22,1,2,3}).SequenceEqual(new double[]{22,1,2,3}),"fit at right end");
var small = new ILRS{Period=2}.Execute(new double[]{4,1,3});
Near(small[2],4);
int prefixes=0, compared=0;
int[] periods=[..Enumerable.Range(1,30),45,50,100,200];
foreach(int n in periods)
{
    var t=new ILRS{Period=n};
    foreach(var x in new[]{samples,step,flat,impulse,rising})
    {
        var before=x.ToArray();
        var y=t.Execute(x);
        Require(y.Count==x.Length && y.Take(n).SequenceEqual(x.Take(n)),"start");
        Require(x.SequenceEqual(before),"input mutated");
        for(int i=n;i<x.Length;i++)
        {
            Near(y[i],Fit(x,i,n));
            compared++;
        }
    }
    var full=t.Execute(samples);
    foreach(var len in Enumerable.Range(0,n+4).Concat(new[]{510,512,513,604,801}))
    {
        Require(t.Execute(samples[..len]).SequenceEqual(full.Take(len)),"prefix");
        prefixes++;
    }
    var correction=samples.ToArray();correction[440]+=10;
    var changed=t.Execute(correction);
    Require(changed.Take(440).SequenceEqual(full.Take(440)) && changed[440]!=full[440],"correction");
    Require(changed.Skip(440+n).SequenceEqual(full.Skip(440+n)),"expired correction");
    foreach(var gap in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
    {
        var x=samples.ToArray();x[440]=gap;
        var y=t.Execute(x);
        Require(y.Take(440).SequenceEqual(full.Take(440)) && y.Skip(440).Take(n).All(double.IsNaN),"gap");
        Require(y.Skip(440+n).SequenceEqual(full.Skip(440+n)),"recovery");
        x[0]=gap;
        Require(double.IsNaN(t.Execute(x)[0]) && t.Execute(x)[n]==full[n],"gap during start");
    }
    Require(t.Execute(samples).SequenceEqual(full),"re-use");
}
foreach(var n in new[]{1024,1025,1500,2000,5000})
{
    var ramp=Enumerable.Range(0,n+3).Select(i=>50000d+i).ToArray();
    var y=new ILRS{Period=n}.Execute(ramp);
    Near(y[n],50000+(n+1)*.5+1);
    Near(y[n+1],Fit(ramp,n+1,n));
}
foreach(var n in new[]{int.MinValue,-1,0})
    Require(new ILRS{Period=n}.Execute(samples).All(double.IsNaN),"invalid");
Require(new ILRS{Period=int.MaxValue}.Execute(samples).SequenceEqual(samples),"short");
var limit=flat.ToArray();limit[430]=double.MaxValue;
Require(double.IsNaN(block.Execute(limit)[430]) && block.Execute(limit)[445]==50000,"overflow recovery");
Console.WriteLine($"ILRS OK: {periods.Length} periods, {compared} decimal comparisons, {prefixes} prefixes, long windows through 5000, gaps and corrections.");
