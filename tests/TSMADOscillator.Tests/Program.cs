using System.Diagnostics;
using TSLab.Script.Handlers;

var osc = new TSMADOscillator();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(osc.Combine == 1, "default");
Check(typeof(TSMADOscillator).FullName == "TSMADOscillator" && osc is IHandler, "compatibility");
Check(typeof(TSMADOscillator).GetProperties().Single().PropertyType == typeof(int), "int Combine");
Check(typeof(TSMADOscillator).GetMethod("Execute")!.GetParameters().Select(x=>x.Name)
    .SequenceEqual(new[]{"open","high","low","close"}), "bindings");
Check(osc.Execute(null!, [1], [1], [1]).Count == 0, "null");
Check(osc.Execute([1], [1], [], [1]).Count == 0, "empty");
Check(osc.Execute([1,2], [1,2], [1,2], [1]).Single() == 0.5, "short input");
double[] open = [10,17,12,10,10,10,13];
double[] high = [12,19,13,10,10,12,13];
double[] low = [8,15,9,10,10,9,13];
double[] close = [12,19,10,10,10,11,13];
var rng = new Random(1212);
const int size = 100001;
var o = new double[size];
var h = new double[size];
var l = new double[size];
var c = new double[size];
for (int i=0; i<size; ++i)
{
    // Exact binary ticks. Include gaps, flat bars and negative prices.
    int start = rng.Next(-25000,25001);
    int end = start + (i % 31 == 0 ? 0 : rng.Next(1,201));
    l[i] = start / 8d;
    h[i] = end / 8d;
    o[i] = rng.Next(start,end+1) / 8d;
    c[i] = rng.Next(start,end+1) / 8d;
}
foreach (int mode in new[]{0,1})
{
    osc.Combine = mode;
    var sample = osc.Execute(open,high,low,close);
    double[] reference = mode == 0 ? [0.75,0.75,0.25,0.5,0.5,2d/3,0.5]
                                    : [0.75,9d/14,0.4,0.5,0.5,2d/3,0.5];
    Check(sample.SequenceEqual(reference),"manual reference");
    Check(osc.Execute([1,2,2],[1,2,2],[1,2,2],[1,2,2]).All(x=>x==0.5),"flat");
    Check(osc.Execute([1],[0],[2],[1])[0]==0.5,"nonpositive range");
    foreach(double m in new[]{double.MaxValue, double.MaxValue*.75, 1, double.Epsilon})
    {
        Check(osc.Execute([-m],[m],[-m],[m])[0]==1,"rise");
        Check(osc.Execute([m],[m],[-m],[-m])[0]==0,"fall");
    }
    foreach(double bad in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
    {
        for(int source=0;source<4;source++)
        {
            double[][] copy=[[..open],[..high],[..low],[..close]];
            copy[source][1]=bad;
            var missing=osc.Execute(copy[0],copy[1],copy[2],copy[3]);
            Check(double.IsNaN(missing[1]) && missing[0]==sample[0],"missing data");
            Check(missing[2]==(source==3 ? 0.25 : reference[2]) &&
                missing.Skip(3).SequenceEqual(sample.Skip(3)),"recovery");
        }
    }
    // A prior close above the high widens the range of the following bar only.
    var changed = osc.Execute(open, high, low, [12,17,10,10,10,11,13]);
    Check(changed[0]==sample[0] && changed[1]==0.5 &&
        changed[2]==(mode==0 ? 0.25 : 0.375) && changed.Skip(3).SequenceEqual(sample.Skip(3)), "correction");
    var before = osc.Execute([10,17],[12,19],[8,15],[12,17]);
    Check(before[0]==sample[0] && before[1]==0.5 && before[1]!=sample[1],"last close");
    var full=osc.Execute(o,h,l,c);
    Check(full.Count==size,"count");
    for(int i=0;i<size;++i)
    {
        decimal width=(decimal)h[i]-(decimal)l[i];
        if (mode==1 && i>0)
            width=Math.Max(width,Math.Max(Math.Abs((decimal)c[i-1]-(decimal)l[i]),
                                          Math.Abs((decimal)c[i-1]-(decimal)h[i])));
        double expected=width==0 ? .5 : (double)(.5m+((decimal)c[i]-(decimal)o[i])/(2*width));
        double error=Math.Abs(full[i]-expected);
        maxError=Math.Max(maxError,error);
        Check(error < 1e-14 && full[i] is >=0 and <=1,"reference "+i);
    }
    for (int n=1;n<400;n++)
        Check(osc.Execute(o[..n],h[..n],l[..n],c[..n]).SequenceEqual(full.Take(n)), "extension");
    Check(osc.Execute(open,high,low,close).SequenceEqual(sample),"state");
}
Console.WriteLine($"{checks} checks passed, max absolute error vs decimal {maxError:G8}");
foreach(int mode in new[]{0,1})
foreach(int count in new[]{100000,100001})
{
    osc.Combine=mode;
    var a=o[..count];var b=h[..count];var d=l[..count];var e=c[..count];
    for(int j=0;j<10;j++) GC.KeepAlive(osc.Execute(a,b,d,e));
    var times=new double[41];
    long bytes=GC.GetAllocatedBytesForCurrentThread();
    for(int j=0;j<times.Length;j++)
    {
        long t=Stopwatch.GetTimestamp();
        var y=osc.Execute(a,b,d,e);
        times[j]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
        GC.KeepAlive(y);
    }
    bytes=(GC.GetAllocatedBytesForCurrentThread()-bytes)/times.Length;
    Array.Sort(times);
    Console.WriteLine($"{count} bars Combine={mode}, median of 41: {times[20]:F4} ms, {bytes} B/run");
}
