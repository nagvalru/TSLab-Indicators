using System.Reflection;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}

ISecurity Security(params (DateTime time, double low, double high)[] tuples)
{
    var sec = DispatchProxy.Create<ISecurity, BarsProxy>();
    ((BarsProxy)(object)sec).Items = tuples.Select(row =>
    {
        var bar = DispatchProxy.Create<IDataBar, ItemProxy>();
        var item = (ItemProxy)(object)bar;
        item.Time = row.time;
        item.Low = row.low;
        item.High = row.high;
        return bar;
    }).ToArray();
    return sec;
}

void Matches(IList<double> actual, params double[] expected)
{
    Check(actual.Count == expected.Length, "Length");
    for (int i = 0; i < expected.Length; ++i)
        Check(expected[i].Equals(actual[i]), $"Mismatch at {i}: expected {expected[i]}, got {actual[i]}");
}

var indicator = new SessionMidPrice();
var a = new DateTime(2026, 12, 1, 0, 0, 0);
var b = a.AddMonths(1);
var c = b.AddDays(3);
const double NA = double.NaN;
Check(indicator.Sessions == 1, "Default offset");
Matches(indicator.Execute(Security()));
try { indicator.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException ex) { Check(ex.ParamName == "source", "Argument"); }
foreach (int n in new[] { -1, 11, int.MinValue, int.MaxValue })
{
    indicator.Sessions = n;
    try { indicator.Execute(Security()); throw new Exception("Offset"); }
    catch (ArgumentOutOfRangeException ex) { Check(ex.ParamName == "Sessions", "Range"); }
}
var data = Security((a,10,20), (a.AddHours(23),6,30), (b,40,50), (b.AddHours(1),32,56), (c,60,70));
indicator.Sessions = 0;
Matches(indicator.Execute(data), 15,18,45,44,65);
Matches(indicator.Execute(Security((a,10,20))),15);
Matches(indicator.Execute(Security((a,-10,-2),(a.AddHours(4),-12,9),(b,0,0))),-6,-1.5,0);
Matches(indicator.Execute(Security((a,double.MaxValue,double.MaxValue),(b,double.MinValue,double.MinValue),
    (c,double.MinValue,double.MaxValue),(c.AddDays(1),double.Epsilon,double.Epsilon))),
    double.MaxValue,double.MinValue,0,double.Epsilon);
var incomplete = Security((a,4,8),(a.AddHours(4),NA,8),(a.AddHours(6),6,9),(b,9,13),(c,6,5));
Matches(indicator.Execute(incomplete),6,NA,NA,11,NA);
Matches(indicator.Execute(Security((a,1,double.PositiveInfinity),(b,double.NegativeInfinity,2),(c,3,3))),NA,NA,3);
indicator.Sessions = 1;
Matches(indicator.Execute(data),NA,NA,18,18,44);
Matches(indicator.Execute(incomplete),NA,NA,NA,NA,11);
indicator.Sessions = 2;
Matches(indicator.Execute(data),NA,NA,NA,NA,18);
var random = new Random(351);
var series = Enumerable.Range(0, 900).Select(i =>
{
    var time = a.AddDays((i / 9) * 2).AddMinutes(i % 9 * 10);
    int low = random.Next(-10000,10000);
    return (time,low:low / 8.0,high:(low + random.Next(500)) / 8.0);
}).ToArray();
var security = Security(series);
for (int n = 0; n <= 10; ++n)
{
    indicator.Sessions = n;
    var answer = indicator.Execute(security);
    for (int i = 0; i < series.Length; ++i)
    {
        var window = series.Take(i+1).GroupBy(x => x.time.Date).Reverse().Skip(n).FirstOrDefault();
        double expected = window == null ? NA : (window.Max(x => x.high) + window.Min(x => x.low)) / 2;
        Check(expected.Equals(answer[i]), $"Window {n} at {i}");
    }
    for (int length = 1; length <= 108; ++length)
        Matches(indicator.Execute(Security(series[..length])), answer.Take(length).ToArray());
    var revised = series.ToArray();
    revised[8] = (series[8].time,-1e6,1e6);
    var modified = indicator.Execute(Security(revised));
    for (int i = 0; i < series.Length; ++i)
        Check(modified[i].Equals((n == 0 ? i == 8 : i / 9 == n) ? 0.0 : answer[i]), $"Correction {n} at {i}");
}
Console.WriteLine($"SessionMidPrice.Tests {checks} checks passed.");

#nullable disable
public class BarsProxy:DispatchProxy{
 public IDataBar[] Items;
 protected override object Invoke(MethodInfo method,object[] args)=>method.Name=="get_Bars"?Items:throw new NotSupportedException(method.Name);
}
public class ItemProxy:DispatchProxy{
 public double Low,High;
 public DateTime Time;
 protected override object Invoke(MethodInfo method,object[] args)=>method.Name switch{
  "get_Date"=>Time,"get_Low"=>Low,"get_High"=>High,_=>throw new NotSupportedException(method.Name)
 };
}
