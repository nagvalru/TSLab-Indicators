using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-8)
    => Require(Math.Abs(a-b) <= eps, $"Expected {b:R}, got {a:R}");

// Independent decimal state-space form. Expand every row in terms of
// the previous state and x, without using the already updated level or speed.
static double[] Reference(double[] x, decimal a, decimal b, decimal c)
{
    decimal d = 1-a, h = (1+a)*b/2, level = 0, speed = 0, accel = 0;
    var y = x.ToArray();
    for (int i=2; i<x.Length; ++i)
    {
        decimal p=(decimal)x[i];
        (level,speed,accel) =
            (d*level+d*speed+d*accel/2+a*p,
             -a*b*level+(1-a*b)*speed+(1-h)*accel+a*b*p,
             -a*b*c*level-a*b*c*speed+(1-h*c)*accel+a*b*c*p);
        y[i]=(double)(level+speed+accel/2);
    }
    return y;
}

var block = new HoltWintersMA();
Require(block.a==.2 && block.b==.1 && block.c==.1,"defaults");
var flat=Enumerable.Repeat(50000d,10000).ToArray();
var result=block.Execute(flat);
Near(result[0],50000);
Near(result[1],50000);
Near(result[2],11050);
Near(result[3],20802.7);
Near(result[4],29386.0898);
Near(result[^1],50000);
var rng=new Random(731);
var x=Enumerable.Range(0,504).Select(i=>i<128?0:15*Math.Sin(i/50d)+100+rng.NextDouble()).ToArray();
var impulse=Enumerable.Range(0,540).Select(i=>i==130?1d:0d).ToArray();
int invalid=0, valid=0;
for(int p=1;p<=3;++p)
for(int q=1;q<=3;++q)
for(int r=1;r<=3;++r)
{
    var t=new HoltWintersMA{a=p/10d,b=q/10d,c=r/10d};
    // Independently classified by eigenvalues and by a 10,000-bar flat series.
    bool unstable=p==1 && r>=2 || p==2 && r==3 && q<=2;
    if(unstable)
    {
        foreach(var data in new[]{Array.Empty<double>(),x[..1],x[..2],x,flat})
        {
            var outp=t.Execute(data);
            Require(outp.Count==data.Length && outp.All(double.IsNaN),"invalid grid point");
        }
        ++invalid;
        continue;
    }
    foreach(var data in new[]{x,flat,impulse})
    {
        var actual=t.Execute(data);
        var expected=Reference(data,p/10m,q/10m,r/10m);
        Require(actual.Count==expected.Length,"count");
        for(int i=0;i<actual.Count;i++) Near(actual[i],expected[i]);
    }
    var all=t.Execute(x);
    for(int n=0;n<=x.Length;++n)
        Require(t.Execute(x[..n]).SequenceEqual(all.Take(n)),"prefix");
    ++valid;
}
Require(valid==19 && invalid==8,"grid");
var original=x.ToArray();
var full=block.Execute(x);
var edit=x.ToArray();
edit[0]=edit[1]=100;
Require(block.Execute(edit).Skip(2).SequenceEqual(full.Skip(2)),"start");
edit[210]+=15;
var modified=block.Execute(edit);
Require(modified.Skip(2).Take(208).SequenceEqual(full.Skip(2).Take(208)) && modified[210]!=full[210],"correction");
foreach(var missing in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
{
    var gap=x.ToArray();gap[0]=missing;gap[240]=missing;
    var y=block.Execute(gap);
    Require(double.IsNaN(y[0]) && double.IsNaN(y[240]),"gap");
    Require(y.Skip(1).Where((_,i)=>i!=239).SequenceEqual(block.Execute(x.Where((_,i)=>i!=240).ToArray()).Skip(1)),"resume");
    foreach(var bad in new[]{missing,0,-0.1,1.1})
    foreach(var h in new[]{new HoltWintersMA{a=bad},new HoltWintersMA{b=bad},new HoltWintersMA{c=bad}})
        Require(h.Execute(x).All(double.IsNaN),"invalid coefficient");
}
var edge=new HoltWintersMA{a=1,b=1,c=1}.Execute(new[]{1d,2d,double.MaxValue,2d});
Require(double.IsNaN(edge[2]) && edge[3]==5,"overflow recovery");
Require(new HoltWintersMA{a=.2,b=.2,c=.25}.Execute(x).All(double.IsFinite),"off grid");
Require(new HoltWintersMA{a=.2,b=.2,c=.29}.Execute(x).All(double.IsNaN),"off grid unstable");
Require(block.Execute(x).SequenceEqual(full) && x.SequenceEqual(original),"re-use");
Console.WriteLine($"HWMA OK: {valid} stable triples vs decimal reference; {invalid} rejected; {valid*(x.Length+1)} prefixes, gaps and overflow.");
