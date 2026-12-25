using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}
void Equal(double actual, double expected)
{
    double error = Math.Abs(actual - expected);
    if (double.IsFinite(error)) maxError = Math.Max(maxError, error);
    Check(double.IsNaN(actual) && double.IsNaN(expected) || error < 1e-7, $"{actual} != {expected}");
}

var instrument = DispatchProxy.Create<ISecurity, Data>();
var data = (Data)(object)instrument;
var block = new LinearRegressionProfile { Length = 10, Rows = 10 };
IList<double> Run(string mode = "POC")
{
    block.OutputMode = mode;
    return block.Execute(instrument);
}
double[] prices = [100,102,101,103,105,104,108,105,106,108,102];
double[] volumes = [8,4,23,2,3,7,9,10,5,19,30];
for (int n = 0; n <= 11; n++)
{
    data.Load(prices[..n],volumes[..n]);
    var poc = Run();
    Check(poc.Count == n, "length");
    if (n == 1) Equal(poc[0],double.NaN);
    if (n < 10) continue;
    Equal(poc[9],n == 10 ? 107.1655145144828 : 103.83275066724147);
    Equal(Run("MiddleChannel")[9],n == 10 ? 107.85454545454546 : 105.84242424242424);
    Equal(Run("UpperChannel")[9],n == 10 ? 110.15131525475432 : 109.86177139278978);
    Equal(Run("LowerChannel")[9],n == 10 ? 105.55777565433658 : 101.82307709205871);
    if (n == 11) Equal(poc[0], double.NaN);
}
data.Load(Enumerable.Repeat(10.0,10).ToArray(),volumes[..10]);
block.Rows = 2;
Equal(Run()[0],10 - 5e-10);
Check(Run()[0]<10, "lowest band must win a positive tie");
Array.Fill(data.L,10); // exact contact with lower edge of top band
Check(Run().All(double.IsNaN),"strict low");
Array.Fill(data.L,9);
Array.Fill(data.H,10);
Check(Run().All(double.IsNaN),"strict high");
Array.Fill(data.H,11);
Array.Fill(data.V,0);
Check(Run().All(double.IsNaN) && Run("ProfileUpper").All(double.IsNaN),"no volume");
Equal(Run("MiddleChannel")[0],10);
data.C[4] = double.NaN;
Check(Run("UpperChannel").All(double.IsNaN),"missing price");
data.C[4] = 10;
data.V[0] = double.NaN;
Check(Run().All(double.IsNaN),"missing volume");
Equal(Run("MiddleChannel")[5],10);
data.Load([0,1,2,3,4,5,6,7,8,9],volumes[..10]);
Equal(Run("MiddleChannel")[9],9);
Check(Run("ProfileLower").Count(double.IsFinite)==4,"round 2.5 away from zero and include first point");

// Independent OLS via normal equations, exhaustive scan over all bands.
double[] Reference(int length, int rows, double dev, string price, string mode, int slot)
{
    var y = Enumerable.Repeat(double.NaN, data.C.Length).ToArray();
    int n = Math.Min(length,y.Length), start=y.Length-n;
    var x = Enumerable.Range(start,n).Select(i => price switch
    {
        "Open" => data.O[i], "Low" => data.L[i], "High" => data.H[i],
        "HL2" => (data.H[i]+data.L[i])/2, "HLC3" => (data.H[i]+data.L[i]+data.C[i])/3,
        "OHLC4" => (data.H[i]+data.L[i]+data.C[i]+data.O[i])/4, _=>data.C[i]
    }).ToArray();
    double sx = 0, sy=0, sxx=0, sxy=0;
    for (int i=0;i<n;i++) {sx+=i;sy+=x[i];sxx+=i*i;sxy+=i*x[i];}
    double b=(n*sxy-sx*sy)/(n*sxx-sx*sx), a=(sy-b*sx)/n;
    double width = dev*Math.Sqrt(x.Select((v,i)=>Math.Pow(v-a-b*i,2)).Average());
    if(width==0) width=1e-9;
    double Edge(int r,int i)=>a+b*i+width*(2.0*r/rows-1);
    var totals=new double[rows];
    for(int r=0;r<rows;r++)
        for(int i=0;i<n;i++)
            if(data.L[start+i]<Edge(r,i) && data.H[start+i]>Edge(r+1,i)) totals[r]+=data.V[start+i];
    int peak=Array.IndexOf(totals,totals.Max());
    int row=(int)Math.Floor(slot*(rows-1.0)/19+0.5);
    for(int i=0;i<n;i++)
        y[start+i]=mode switch
        {
            "LowerChannel"=>Edge(0,i), "UpperChannel"=>Edge(rows,i), "MiddleChannel"=>a+b*i,
            _ when totals.Max()==0=>double.NaN,
            "ProfileLower" or "ProfileUpper" => i<=(int)decimal.Round(n*(decimal)totals[row]/(4*(decimal)totals[peak]),MidpointRounding.AwayFromZero)
                ? Edge(row+(mode=="ProfileUpper"?1:0),i) : double.NaN,
            _ => (Edge(peak,i)+Edge(peak+1,i))/2
        };
    return y;
}
var random=new Random(409);
double[] x=Enumerable.Range(0,100001).Select(i=>50+0.0004*i+random.NextDouble()*4+(i%101==0?25:0)).ToArray();
double[] v=Enumerable.Range(0,x.Length).Select(i=>random.NextDouble()*60).ToArray();
foreach(int count in new[]{5,10,11,53,501,620})
{
    data.Load(x[..count],v[..count]);
    foreach (string source in new[]{"Open","Close","High","Low","HL2","HLC3","OHLC4","unknown"})
    foreach ((int len,int rows,double dev,int index) in new[]{(10,2,0.1,0),(50,10,2.0,13),(100,20,1.7,5),(500,100,10.0,19)})
    foreach(string mode in new[]{"LowerChannel","MiddleChannel","UpperChannel","POC","ProfileLower","ProfileUpper","unknown"})
    {
        block.Length=len;block.Rows=rows;block.Deviation=dev;block.Source=source;block.RowIndex=index;
        var actual=Run(mode);var expected=Reference(len,rows,dev,source,mode,index);
        for(int i=0;i<count;i++)Equal(actual[i],expected[i]);
    }
}
block=new LinearRegressionProfile();
data.Load(prices,volumes);
var one=Run();
data.Load(prices[..10],volumes[..10]);
var two=Run();
Check(one[9]!=two[9],"independent history");
data.Load(prices,volumes);
for(int i=0;i<one.Count;i++)Equal(Run()[i],one[i]);
Console.WriteLine($"{checks} checks passed, maximum absolute error {maxError:G5}");
foreach (int count in new[]{100000,100001})
{
    data.Load(x[..count],v[..count]);
    foreach (var mode in new[]{"POC","MiddleChannel"})
    {
        block.OutputMode=mode;
        for(int i=0;i<22;i++)block.Execute(instrument);
        var times=new double[41];
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<times.Length;i++)
        {
            long t=Stopwatch.GetTimestamp();
            var result=block.Execute(instrument);
            times[i]=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            GC.KeepAlive(result);
        }
        bytes=(GC.GetAllocatedBytesForCurrentThread()-bytes)/times.Length;
        Array.Sort(times);
        Console.WriteLine($"{count} bars {mode} L=100 R=20 D=2, median of 41 runs {times[20]:F4} ms, {bytes} B/run");
    }
}
public class Data : DispatchProxy
{
    public double[] O=[],L=[],H=[],C=[],V=[];
    public void Load(double[] close,double[] vol)
    {
        C=close;V=vol;
        O=C.Select((x,i)=>x+Math.Sin(i)*0.4).ToArray();
        L=C.Select(x=>x-1).ToArray();H=C.Select(x=>x+1).ToArray();
    }
    protected override object Invoke(MethodInfo? m,object?[]? args)=>m?.Name switch
    {
        "get_OpenPrices"=>O, "get_ClosePrices"=>C, "get_HighPrices"=>H, "get_LowPrices"=>L,
        "get_Volumes"=>V, _=>throw new NotSupportedException(m?.Name)
    };
}
