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

var handler = new DailyCloseVWAP();
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
IList<double> Run(params Row[] input)
{
    feed.Bars = input.Select(r => (IDataBar)new DataBar(r.date, r.close, r.close, r.close, r.close, r.volume, 0)).ToArray();
    feed.C = input.Select(r => r.close).ToArray();
    return handler.Execute(security);
}

Check(!typeof(DailyCloseVWAP).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "no parameters");
Check(Run().Count == 0, "empty");
var midnight = new DateTime(2026, 12, 9);
Row Bar(int minute, double price, double volume) => new(midnight.AddMinutes(minute), price, volume);
var data = new[] { Bar(-3,100,1), Bar(-2,110,3), Bar(-1,70,0), Bar(0,150,0), Bar(1,160,2), Bar(2,175,3), Bar(3,60,0) };
var expected = new[] { 100d,107.5,107.5,double.NaN,160,169,169 };
var first = Run(data);
Check(first.SequenceEqual(expected), "midnight, zero volume before and after a trade");
Check(Run(data[1..]).SequenceEqual([110d,110,double.NaN,160,169,169]), "partial first day");
Check(Run(Bar(1,8,2),Bar(1,2,1),Bar(330,3,1),Bar(5000,10,5)).SequenceEqual([8d,6,5.25,10]), "duplicate timestamp and missing days");
Check(Run(Bar(1,-10,1),Bar(2,5,2)).SequenceEqual([-10d,0]), "negative prices, true zero");
Check(Run(Bar(1,10,0),Bar(2,0,0)).All(double.IsNaN), "no volume");
Check(Run(Bar(0,6,1),Bar(-1,9,2),Bar(0,12,1)).SequenceEqual([6d,8,12]), "only a later date resets the sums");
Check(Run(Bar(1,2,3),Bar(2,double.NaN,1),Bar(3,5,2),Bar(1440,9,3)).SequenceEqual([2d,double.NaN,double.NaN,9]), "missing price expires at next date");
Check(Run(Bar(0,7,2),Bar(1,7,0),Bar(2,7,20),Bar(3,1007,22))[^1] == 507, "flat then spike");
Check(first.SequenceEqual(expected), "subsequent executions do not mutate a previous output");

var random = new Random(1905);
for (int sample = 0; sample < 60; sample++)
{
    int n = 64 + sample;
    var x = Enumerable.Range(0,n).Select(i => Bar(i * 35 - 160, random.Next(-120, 1200) / 10.0,
        random.Next(5) == 0 ? 0 : random.Next(1, 200) / 100.0)).ToArray();
    var y = Run(x);
    Check(feed.C.SequenceEqual(x.Select(v => v.close)), "input unchanged");
    for (int i = 0; i < n; i++)
    {
        decimal vv = 0, pv = 0;
        for (int j = i; j >= 0 && x[j].date.Date == x[i].date.Date; j--)
        {
            vv += (decimal)x[j].volume;
            pv += (decimal)x[j].close * (decimal)x[j].volume;
        }
        Check(vv == 0 ? double.IsNaN(y[i]) : Math.Abs((double)(pv / vv) - y[i]) < 1e-10, "independent decimal scan");
        Check(Run(x[..(i+1)]).SequenceEqual(y.Take(i+1)), "additional bars");
        var revised = x[..(i+1)];
        revised[i] = revised[i] with { close = 250, volume = 99 };
        Check(Run(revised).Take(i).SequenceEqual(y.Take(i)), "open bar update");
    }
}
if (args.Length != 0)
{
    var cases = JsonSerializer.Deserialize<Original[]>(File.ReadAllBytes(args[0]),
        new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals })!;
    foreach (var row in cases)
        Check(Run(row.data).SequenceEqual(row.y), row.name);
    Console.WriteLine($"{cases.Length} original cases, {cases.Sum(r => r.y.Length)} exact values including {cases.Sum(r => r.y.Count(double.IsNaN))} NaN");
}
Console.WriteLine($"PASS: {checks} checks");

record Row(DateTime date, double close, double volume);
record Original(string name, Row[] data, double[] y);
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
