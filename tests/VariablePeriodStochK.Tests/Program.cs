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

var handler = new VariablePeriodStochK();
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

Check(!typeof(VariablePeriodStochK).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "no parameters");
Check(Run([], []).Count == 0, "empty");
Row Candle(double p) => new(p, p+1, p-1, p);
var data = new double[] {100,106,108,115,116,118,124,134,144,148}.Select(Candle).ToArray();
double[] periods = [2,2,2,2,2,3,3,2,7,2];
Check(Run([new Row(7,10,5,9),new Row(9,12,8,11),new Row(11,14,9,13)], [10,10,10])
    .SequenceEqual([80d, 600d/7, 800d/9]), "includes current candle from bar zero");
Check(Run(data, Enumerable.Repeat(1d,10).ToArray()).All(v => v == 50), "period one uses the candle range");
Check(Run([new Row(2,2,2,2),new Row(2,4,2,2),new Row(2,4,1,4)], [3,3,3])
    .SequenceEqual([0d,0d,100d]), "flat, low, high");
Check(Run([new Row(0,1e-14,0,9e-15)], [1])[0] == 90, "tiny positive range");
Check(Run([new Row(8,10,0,9),new Row(9,9,8,8),new Row(8,9,8,8),new Row(8,9,8,8)], [1,2,2,4])
    .SequenceEqual([90d,80d,0d,80d]), "old extreme leaves and re-enters");
Check(Run(data, [-2,-1,0,1.5,2.5,3.5,4.5,-1.5,1.4999,2.5001]).SequenceEqual(
      Run(data, [1,1,1,2,2,4,4,1,1,3])), "ties to even, minimum");
Check(Run(data, Enumerable.Repeat(100000d,10).ToArray()).Last() == 98, "long period");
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
        var slice = x[Math.Max(0,i + 1 - n)..(i+1)];
        double low = slice.Min(r => r.l);
        double high = slice.Max(r => r.h);
        double value = low == high ? 0 : (x[i].c - low) / (high - low) * 100;
        Check(Math.Abs(value - y[i]) < 1e-11, "direct scan");
        Check(Run(x[..(i+1)],p[..(i+1)]).SequenceEqual(y.Take(i+1)), "adding bars");
        Check(handler.Execute(security,p[i],i).Equals(y[i]), "indexed without context");
        var revised = x[..(i+1)];
        revised[i] = Candle(999);
        var changed = Run(revised,p[..(i+1)]);
        Check(changed.Take(i).SequenceEqual(y.Take(i)), "open bar");
        Check(handler.Execute(security,p[i],i) == changed[i], "revised high, low and close");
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
    {
        Check(Run(row.data, row.period).SequenceEqual(row.y), row.name);
        for (int i = 0; i < row.y.Length; i++)
            Check(handler.Execute(security, row.period[i], i) == row.y[i], row.name + " indexed");
    }
    Console.WriteLine($"{cases.Length} original cases, {cases.Sum(r => r.y.Length)} exact values");
}
var second = DispatchProxy.Create<ISecurity, Feed>();

var other = Run(data,periods);
var secondBars = data.Select((r,i) => Candle(200 + i*10)).ToArray();
Load(second,secondBars);
var otherValues = handler.Execute(second,periods);
for (int i = data.Length - 1; i >= 0; --i)
{
    Check(handler.Execute(security,periods[i],i).Equals(other[i]), "indexed, first security");
    Check(handler.Execute(second,periods[i],i).Equals(otherValues[i]), "indexed, second security");
}
Throws<ArgumentOutOfRangeException>(() => handler.Execute(security,2d,-1));
Throws<ArgumentOutOfRangeException>(() => handler.Execute(security,2d,data.Length));
Console.WriteLine($"PASS: {checks} checks");

record Row(double o, double h, double l, double c);
record Original(string name, Row[] data, double[] period, double[] y);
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
