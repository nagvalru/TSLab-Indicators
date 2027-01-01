using TSLab.Script.Handlers;
using TSLab.Script;
using TSLab.DataSource;
using System.Reflection;
using System.Diagnostics;
using TSLabIndicators;
IQueueData Level(double p,double v){
 var item=DispatchProxy.Create<IQueueData,Stub>();
 ((Stub)(object)item).Read=(m,_)=>m.Name switch{
    "get_Price"=>p,"get_Quantity"=>v,_=>throw new NotSupportedException(m.Name)
 };
 return item;
}
var sec=DispatchProxy.Create<ISecurity,Stub>();
var ctx=DispatchProxy.Create<IContext,Stub>();
int checks=0, queueCalls=0, interval=1;
void Check(bool ok)
{
    if (!ok) throw new Exception($"Check {checks+1} failed.");
    checks++;
}
var folder = Directory.CreateTempSubdirectory("TT-QueueDelta-");
string path = folder.FullName;
var start = new DateTime(2026,12,10,12,0,0);
IDataBar[] bars = [];
Dictionary<string,object> objects = new();
bool closed = true;
((Stub)(object)ctx).Read = (m,a) =>
{
    switch(m.Name)
    {
        case "get_BarsCount": return bars.Length;
        case "get_IsLastBarClosed": return closed;
        case "LoadObject": return objects.GetValueOrDefault((string)a[0]!)!;
        case "StoreObject": objects[(string)a[0]!] = a[1]!; return null!;
        default: throw new NotSupportedException(m.Name);
    }
};
IQueueData[] bid = [], ask = [];
string symbol = "Example373";
((Stub)(object)sec).Read = (m,a) =>
{
    if (m.Name is "GetBuyQueue" or "GetSellQueue")
    {
        ++queueCalls;
        Check((int)a[0]! == bars.Length-1);
        return m.Name=="GetBuyQueue" ? bid : ask;
    }
    return m.Name switch
    {
        "get_Bars"=>bars, "get_Symbol"=>symbol, "get_DataSource"=>null!,
        "get_IntervalInstance"=>new Interval(interval,DataIntervals.MINUTE),
        _=>throw new NotSupportedException(m.Name)
    };
};
var block = new QueueDelta { Context=ctx, VariableId="A" };
void SetBook(double[] buys, double[] sells)
{
    bid=buys.Select((q,i)=>Level(100-i,q)).ToArray();
    ask=sells.Select((q,i)=>Level(101+i,q)).ToArray();
}
IDataBar Bar(int i) => new DataBar { Date=start.AddMinutes(i) };
void Run(int n, double[] expected, int offset=0)
{
    bars=Enumerable.Range(offset,n).Select(Bar).ToArray();
    var values=block.Execute(sec);
    if (!values.SequenceEqual(expected))
        throw new Exception($"{checks}: expected {string.Join(',',expected)}, got {string.Join(',',values)}");
    Check(values.Count==bars.Length);
}
try
{
    Check(block.DirPath=="%temp%" && !block.Record);
    block.DirPath=path;
    SetBook([10,20],[25]);
    Run(0,[]); Run(1,[0]);
    Check(queueCalls==0 && !Directory.EnumerateFiles(path).Any());
    block.Record=true;
    Run(2,[0,15]);
    Check(new QDelta().Execute(sec).All(v=>v==-5));
    var file=Path.Combine(path,"Example373_1M.txt");
    Check(File.ReadAllLines(file).SequenceEqual(["2026.12.10 12:01:00.000;15"]));
    int calls=queueCalls;
    SetBook([10],[29]);
    Run(2,[0,15]); Check(calls==queueCalls);
    SetBook([],[12]); Run(3,[0,15,15]);
    SetBook([20],[6,33]); Run(6,[0,15,15,15,15,-14]);
    Check(File.ReadAllLines(file).Length==2);
    block.Record=false; SetBook([3],[10]); Run(7,[0,15,15,15,15,-14,7]);
    Run(4,[15,15,-14,7],3);
    SetBook([5],[]); Run(1,[7],7);
    Run(1,[7],8);
    block.VariableId="B"; Run(7,[0,15,15,15,15,-14,-14]);
    block.VariableId="A"; symbol="Other"; Run(2,[0,0]);
    SetBook([13],[2]); Run(3,[0,0,-11]);
    interval=2; Run(3,[0,0,0]);
    interval=1; symbol="Example373"; Run(7,[0,15,15,15,15,-14,-14]);
    block.DirPath=Path.Combine(path,"new"); Run(2,[0,0]);
    SetBook([0.3,1],[0.1,1.2]); Run(3,[0,0,0]);
    SetBook([1],[Math.BitIncrement(1)]); Run(4,[0,0,0,2e-16]); // Shortest decimal quantity is 1.0000000000000002.
    SetBook([1],[Math.BitDecrement(1)]); Run(5,[0,0,0,2e-16,-1e-16]);
    Check(!Directory.Exists(block.DirPath));
    closed=false;
    try { block.Execute(sec); throw new Exception("Open bar accepted"); }
    catch (InvalidOperationException) { }
    closed=true;
    symbol="Invalid/Symbol";
    try { block.Execute(sec); throw new Exception("Path separator accepted"); }
    catch (ArgumentException) { }
    symbol="Example373"; block.DirPath=path;
    File.WriteAllText(file,"bad\n2026.12.10 12:00:00.001;10\n2026.12.10 12:01:00.000;-3.5\n"+
        "2026.12.10 12:01:00.000;15\n2026.12.10 12:02:00.000;NaN\n2026.12.10 12:04:00.000;8");
    objects.Clear();
    Run(2,[0,-3.5]);
    SetBook([50],[100]); Run(5,[0,-3.5,-3.5,-3.5,8]);
    block.Record=true;
    Run(6,[0,-3.5,-3.5,-3.5,8,50]);
    Check(File.ReadLines(file).Last()=="2026.12.10 12:05:00.000;50");
    using (File.Open(file,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) { }
    Run(4,[0,-3.5,-3.5,-3.5]);
    Run(6,[0,-3.5,-3.5,-3.5,8,50]);
    Check(File.ReadLines(file).Count()==7);
    var random=new Random(373);
    symbol="Stream"; block.Record=false; Run(1,[0]);
    var expected=new List<double>{0};
    for (int i=0;i<200;i++)
    {
        var b=Enumerable.Range(0,random.Next(10)).Select(_=>random.Next(1,100)/10.0).ToArray();
        var a=Enumerable.Range(0,random.Next(10)).Select(_=>random.Next(1,100)/10.0).ToArray();
        SetBook(b,a);
        var pairs=a.Zip(b,(x,y)=>(decimal)x-(decimal)y).ToArray();
        expected.Add(pairs.Length==0?expected[^1]:(double)pairs.Sum());
        Run(expected.Count,expected.ToArray());
    }
    symbol="Long"; objects.Clear();
    bars=Enumerable.Range(0,100000).Select(Bar).ToArray();
    void Measure(string label)
    {
        long initial=GC.GetAllocatedBytesForCurrentThread();
        var sw=Stopwatch.StartNew();
        var output=block.Execute(sec);
        sw.Stop();
        long bytes=GC.GetAllocatedBytesForCurrentThread()-initial;
        for(int i=0;i<output.Count;i++) Check(output[i]==(i==100000 ? 15 : 0));
        Console.WriteLine($"{label} {bars.Length} bars {sw.Elapsed.TotalMilliseconds:F3} ms {bytes} bytes");
    }
    SetBook([10,20],[25]);
    Measure("Initial");
    bars=[..bars,Bar(100000)];
    Measure("Next");
    Console.WriteLine($"QueueDelta: {checks} checks passed");
}
finally
{
    File.Delete(Path.Combine(path,"Example373_1M.txt"));
    folder.Delete();
}

public class Stub : DispatchProxy
{
    public Func<MethodInfo,object?[],object> Read = null!;
    protected override object Invoke(MethodInfo? method,object?[]? args)=>Read(method!,args!);
}
