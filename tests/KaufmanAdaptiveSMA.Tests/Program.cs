using System.Diagnostics;
using TSLab.Script.Handlers.Options;

int checks = 0;
double maxError = 0;
var h = new KaufmanAdaptiveSMA();
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
// Deliberately use a full backwards scan and an independent rule for ties.
double Reference(double[] x, int i, double n, bool even)
{
    if (!double.IsFinite(n)) n = 1;
    n = Math.Clamp(n, 1, i + 1);
    int floor = (int)n;
    double f = n - floor;
    int len = floor + (f > .5 || (f == .5 && (!even || floor % 2 == 1)) ? 1 : 0);
    decimal sum = 0;
    for (int j = i; j > i - len; --j)
    {
        if (double.IsNaN(x[j])) return double.NaN;
        sum += (decimal)x[j];
    }
    return (double)(sum / len);
}
void Verify(double[] x, double[] p)
{
    var y = h.Execute(x,p);
    Check(y.Count == Math.Min(x.Length,p.Length),"length");
    for (int i = 0; i < y.Count; i++)
    {
        var expected = Reference(x,i,p[i],h.RoundToEven);
        double error = expected.Equals(y[i]) ? 0 : Math.Abs(expected-y[i]);
        maxError = Math.Max(maxError,error);
        Check(error <= 2e-10, $"bar {i}, period {p[i]}, expected {expected}, got {y[i]}");
    }
}
Check(!h.RoundToEven && h.GetType().FullName=="KaufmanAdaptiveSMA","defaults");
Check(h.Execute(null!, [1]).Count==0 && h.Execute([1],null!).Count==0, "null");
double[] bounds = [1,0,-1,.49,1.5,2.4,2.5,2.6,3.5,4.5,7.5, .99, double.NaN,
    double.PositiveInfinity,double.NegativeInfinity,double.MaxValue,(double)int.MaxValue+2];
var random = new Random(93245);
var prices = Enumerable.Range(0,2000).Select(i=>random.Next(800,1200)/10.0).ToArray();
var periods = prices.Select((_,i)=> i%3==0 ? bounds[i%bounds.Length] : random.Next(1,151)+.5).ToArray();
foreach (bool even in new[]{false,true})
{
    h.RoundToEven = even;
    Check(h.Execute([2,4,6],[1,1,2.5])[2]==(even?5:4),"2.5");
    Check(h.Execute([2,4,6,8],[1,1,2,4]).SequenceEqual(new double[]{2,4,5,5}),"expansion");
    Check(h.Execute([2,4,6],[1,2,double.MaxValue])[2]==4,"clamp before int cast");
    Check(h.Execute([2,4,6,8,10],[1,2,3,4,3.5])[4]==7,"3.5");
    Verify([2,double.NaN,3,3,6,8,2], [1,2,1,4,2,2,7]);
    Check(h.Execute([1e20,1,-1e20,3,5],[1,2,3,1,2]).SequenceEqual(new double[]{1e20,5e19,1d/3,3,4}),"cancellation");
    Check(h.Execute([double.MaxValue,double.MaxValue,1,3],[1,2,1,2])[1]==double.MaxValue,"overflow");
    Check(h.Execute([double.MaxValue,double.MaxValue,1,3],[1,2,1,2])[3]==2,"recovery");
    double pos = double.PositiveInfinity, neg = double.NegativeInfinity;
    Check(h.Execute([pos,3,neg,2,4,6],[1,2,3,2,2,6]).SequenceEqual(new double[]{pos,pos,double.NaN,neg,3,double.NaN}),"infinity");
    Verify([],[]); Verify([1,2],[9]); Verify([2],[1,2]); Verify([1],[]);
    Verify([2,4,6,1,3,4,5,4,1], [1,3,1,4,2,5,1,2,8]);
    Verify([10,10,1,1,1,11,0,1],[9,9,2,2,4,1,2,3]);
    Verify([1e12,1.25,2.25,3,1,2],[1,1,2,3,4,5]);
    Verify(Enumerable.Repeat(42d,2000).ToArray(), periods);
    Verify(prices,periods);
    var baseline=h.Execute(prices,periods);
    for(int n=1;n<300;n++)
        Check(h.Execute(prices[..n],periods[..n]).SequenceEqual(baseline.Take(n)), "extension");
    var corrected=(double[])prices.Clone();
    corrected[919]=-9999;
    var updated=h.Execute(corrected,periods);
    Verify(corrected,periods);
    Check(updated.Take(919).SequenceEqual(baseline.Take(919)),"correction changed earlier outputs");
    corrected[^1]=-20000;
    Check(h.Execute(corrected,periods).Take(1999).SequenceEqual(updated.Take(1999)),"last input");
    for(int j=0;j<90;j++)
        Verify(prices.Select(v=>random.Next(17)==0 ? double.NaN : v).ToArray(),
            prices.Select((_,i)=>i%5==1?bounds[random.Next(bounds.Length)]:random.NextDouble()*130).ToArray());
    Check(h.Execute(prices,periods).SequenceEqual(baseline),"state leakage");
}
Console.WriteLine($"{checks} checks passed, max absolute error vs decimal scan {maxError:G8}");
foreach(bool even in new[]{false,true})
foreach(int count in new[]{100000,100001})
{
    h.RoundToEven=even;
    var x=Enumerable.Range(0,count).Select(i=>prices[i%prices.Length]).ToArray();
    var p=Enumerable.Range(0,count).Select(i=>new[]{50.5,100.5,200.5}[i/25%3]).ToArray();
    for(int j=0;j<10;j++) GC.KeepAlive(h.Execute(x,p));
    var times=new double[41];
    long bytes=GC.GetAllocatedBytesForCurrentThread();
    for(int j=0;j<times.Length;j++)
    {
        long t=Stopwatch.GetTimestamp();
        var y=h.Execute(x,p);
        times[j]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        GC.KeepAlive(y);
    }
    bytes=(GC.GetAllocatedBytesForCurrentThread()-bytes)/times.Length;
    Array.Sort(times);
    Console.WriteLine($"{count} bars RoundToEven={even}, median of 41: {times[20]:F4} ms, {bytes} B/run");
}
