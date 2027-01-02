using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { ++checks; return; }
    throw new Exception($"Expected {typeof(T).Name}");
}
static T Stub<T>(Func<MethodInfo, object?> read) where T : class
{
    var stub = DispatchProxy.Create<T, MarketData>();
    ((MarketData)(object)stub).Read = (m, _) => read(m);
    return stub;
}
static ISecurity Source((double volume, int ticks, double[] tape)[] rows, double lot = 1)
{
    var bars = rows.Select(r => Stub<IDataBar>(m => m.Name switch
    {
        "get_Volume" when r.ticks>0 => r.volume,
        "get_TicksCount" => Convert.ChangeType(r.ticks, m.ReturnType),
        _ => throw new NotSupportedException(m.Name)
    })).ToArray();
    var instrument = DispatchProxy.Create<ISecurity, MarketData>();
    ((MarketData)(object)instrument).Read = (m,args) => m.Name switch
    {
        "get_Bars" => bars,
        "get_LotSize" => Convert.ChangeType(lot, m.ReturnType),
        "GetTrades" => Tape(rows[(int)args[0]!]),
        _ => throw new NotSupportedException(m.Name)
    };
    return instrument;

    static ITrade[] Tape((double volume, int ticks, double[] tape) row)
    {
        if (row.ticks>0) throw new Exception("Bar count already provided.");
        return row.tape.Select(q => Stub<ITrade>(method =>
            method.Name == "get_Quantity" ? q : throw new NotSupportedException(method.Name))).ToArray();
    }
}
var block = new AvgTradeSize();
Throws<ArgumentNullException>(() => block.Execute(null!));
Check(block.Execute(Source([])).Count == 0, "Empty input");
Throws<ArgumentOutOfRangeException>(() => block.Execute(Source([(1,1,[])],0)));
Throws<ArgumentException>(() => block.Execute(Source([(double.NaN,1,[])])));
Throws<ArgumentException>(() => block.Execute(Source([(1,0,[-1])])));
Throws<ArgumentException>(() => block.Execute(Source([(1,0,[double.PositiveInfinity])])));
Throws<OverflowException>(() => block.Execute(Source([(double.MaxValue,1,[]),(double.MaxValue,1,[])])));
void Series((double volume,int ticks,double[] tape)[] data, double lot, params double[] expected)
{
    var got=block.Execute(Source(data,lot));
    Check(got.SequenceEqual(expected), $"Got {string.Join(',',got)}");
}
Series([(0,0,[]),(95,0,[]),(5,1,[]),(99,0,[]),(7,0,[3,4])],
    1, double.NaN,double.NaN,5,5,4);
Series([(10,1,[]),(100,1,[]),(50,2,[])],10,1,5.5,4);
Series([(95,0,[10,20]),(0,0,[]),(20,2,[99])],10,1.5,1.5,1.25);
Series([(133,73,[]),(290,90,[])],1,133d/73,423d/163);
Series([(0,1,[]),(0,0,[])],1,0,0);
Series([(int.MaxValue,int.MaxValue,[]),(int.MaxValue,int.MaxValue,[])],1,1,1);
Series([(1e16,1,[]),(1,1,[]),(1,1,[])],1,1e16,1e16/2,(1e16+2)/3);
var rng=new Random(486);
foreach (var lot in new[]{1,10,100})
{
    var data=Enumerable.Range(0,1800).Select(i=>
    {
        int n=i%17==0?0:rng.Next(1,13);
        var prints=Enumerable.Range(0,n).Select(_=>rng.Next(1,500)/1000d).ToArray();
        int ticks=i%3==0?n:0;
        return (volume:ticks>0?(double)prints.Sum(v=>(decimal)v):99.0,ticks,tape:prints);
    }).ToArray();
    void Verify((double volume,int ticks,double[] tape)[] rows)
    {
        var actual=block.Execute(Source(rows,lot));
        decimal lots=0;
        long count=0;
        Check(rows.Length==actual.Count,"Number of bars");
        for (int i=0;i<rows.Length;i++)
        {
            // Complete tape is known, including for bars with a reported trade count.
            foreach (var size in rows[i].tape) { lots+=(decimal)size/lot;count++; }
            double expected=count==0?double.NaN:(double)(lots/count);
            Check(expected.Equals(actual[i]) || Math.Abs(expected-actual[i])<=5e-16*Math.Abs(expected),$"Mismatch at {i}: {expected:R} vs {actual[i]:R}");
        }
    }
    Verify(data);
    Verify(data[20..]);
    var baseline=block.Execute(Source(data,lot));
    for (int end=1;end<=60;end++)
        Check(block.Execute(Source(data[..end],lot)).SequenceEqual(baseline.Take(end)), "A later bar changed the prefix");
    var old=data[100];
    data[100]=(5,0,[3,2]);
    Verify(data);
    data[100]=old;
    Check(block.Execute(Source(data,lot)).SequenceEqual(baseline), "Restoring input restores all bars");
}
Console.WriteLine($"AvgTradeSize.Tests {checks} checks passed.");
public class MarketData : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
