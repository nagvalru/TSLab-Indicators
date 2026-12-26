using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

var handler = new VariablePeriodATR();
var security = DispatchProxy.Create<ISecurity, Feed>();
void Load(ISecurity sec, Row[] bars)
{
    var feed = (Feed)(object)sec;
    feed.Bars = bars.Select((r, i) => (IDataBar)new DataBar(new DateTime(2026,1,1).AddMinutes(i),
        r.o, r.h, r.l, r.c, 1, 0)).ToArray();
    feed.C = bars.Select(r => r.c).ToArray();
}
IList<double> Run(Row[] bars, double[] periods)
{
    Load(security, bars);
    return handler.Execute(security, periods);
}
void Throws<T>(Action act) where T : Exception
{
    try { act(); }
    catch (T) { checks++; return; }
    throw new Exception("Expected " + typeof(T));
}

Check(!typeof(VariablePeriodATR).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "no parameters");
Check(Run([], []).Count == 0, "empty");
Row Candle(double p) => new(p, p+1, p-1, p);
var data = new double[] {100,106,108,115,116,118,124,134,144,148}.Select(Candle).ToArray();
double[] periods = [2,2,2,2,2,3,3,2,7,2];
double[] expected = [2,4.5,4,6,4,11d/3,43d/9,8.125,173d/28,7.28125];
var actual = Run(data, periods);
Check(actual.Zip(expected).All(p => Math.Abs(p.First-p.Second)<1e-12), "resuming independent series");
Check(Run(data[..3], [1,1,1]).SequenceEqual([2d,4.5,3]), "two initial bars at period 1");
Check(Run(data, [-2,-1,0,1.5,2.5,3.5,4.5,-1.5,1.4999,2.5001]).SequenceEqual(
      Run(data, [1,1,1,2,2,4,4,1,1,3])), "ties to even, minimum");
Check(Run(data, Enumerable.Repeat(100000d,10).ToArray()).Last() == 5.9, "long period");
Check(Run(Enumerable.Repeat(new Row(9,9,9,9),10).ToArray(), periods).All(y => y == 0), "flat");
Throws<ArgumentException>(() => Run(data, [1]));
foreach (var value in new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity, 2147483648d})
    Throws<OverflowException>(() => Run([data[0]], [value]));

var rng = new Random(143);
for (int length = 1; length <= 80; ++length)
{
    var x = Enumerable.Range(0,length).Select(i => Candle(rng.Next(1,1500)/10.0)).ToArray();
    var p = x.Select(_ => rng.Next(-4,70)*0.5).ToArray();
    var initial = p.ToArray();
    var y = Run(x,p);
    for (int i=0; i<length; ++i)
    {
        int n = Math.Max(1, (int)Math.Round(p[i], MidpointRounding.ToEven));
        decimal value = 0, sum = 0;
        for (int j=0; j<=i; ++j)
        {
            var r = x[j];
            double close = x[Math.Max(j-1,0)].c;
            decimal tr = (decimal)Math.Max(close,r.h) - (decimal)Math.Min(close,r.l);
            sum += tr;
            value = j<=n ? sum/(j+1) : (value*(n-1)+tr)/n;
        }
        Check(Math.Abs((double)value-y[i])<1e-10,"independent range and Wilder smoothing");
        Check(Run(x[..(i+1)],p[..(i+1)]).SequenceEqual(y.Take(i+1)), "adding bars");
        Check(handler.Execute(security,p[i],i).Equals(y[i]), "indexed without context");
        var revised = x[..(i+1)];
        revised[i] = Candle(999);
        Check(Run(revised,p[..(i+1)]).Take(i).SequenceEqual(y.Take(i)), "open bar");
    }
    Check(initial.SequenceEqual(p), "periods unmodified");
}
foreach (var field in new[] {"h","l","c"})
foreach (int gap in new[] {0,2,6})
{
    var x = data.ToArray();
    x[gap] = field switch {
        "h" => x[gap] with { h = double.NaN },
        "l" => x[gap] with { l = double.NaN },
        _ => x[gap] with { c = double.NaN }
    };
    var y = Run(x, periods);
    for(int i=0; i<y.Count; i++)
        Check(y[i].Equals(handler.Execute(security, periods[i], i)), $"gap {field} {gap} at {i}");
}
if (args.Length != 0)
{
    var cases = JsonSerializer.Deserialize<Original[]>(File.ReadAllBytes(args[0]),
        new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals })!;
    foreach (var row in cases)
        Check(Run(row.data, row.period).SequenceEqual(row.y), row.name);
    Console.WriteLine($"{cases.Length} original cases, {cases.Sum(r => r.y.Length)} exact values");
}
var second = DispatchProxy.Create<ISecurity, Feed>();
var context = DispatchProxy.Create<IContext, Cache>();
handler.Context = context;
var other = Run(data,periods);
var secondBars = data.Select((r,i) => Candle(200 + i*10)).ToArray();
Load(second,secondBars);
var otherValues = handler.Execute(second,periods);
for (int i = data.Length - 1; i >= 0; --i)
{
    Check(handler.Execute(security,periods[i],i).Equals(other[i]), "indexed, first security");
    Check(handler.Execute(second,periods[i],i).Equals(otherValues[i]), "indexed, second security");
}
Check(((Cache)(object)context).Entries.Count==6,"separate keys per source and period");
Console.WriteLine($"PASS: {checks} checks");

record Row(double o, double h, double l, double c);
record Original(string name, Row[] data, double[] period, double[] y);
public class Cache : DispatchProxy
{
    public Dictionary<string,object> Entries = new();
    protected override object Invoke(MethodInfo? m, object?[]? args)
    {
        if (m?.Name != "GetData") throw new NotSupportedException(m?.Name);
        var key = (string)args![0]!;
        if (!Entries.TryGetValue(key,out var value))
            Entries[key] = value = ((Delegate)args[2]!).DynamicInvoke()!;
        return value;
    }
}
public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    public double[] C = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => Bars,
        "get_ClosePrices" => C,
        _ => throw new NotSupportedException(m?.Name)
    };
}
