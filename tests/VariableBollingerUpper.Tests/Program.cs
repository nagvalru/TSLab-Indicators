using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

void Throws<T>(Action act) where T : Exception
{
    try { act(); }
    catch (T) { checks++; return; }
    throw new Exception("Expected " + typeof(T));
}

var h = new VariableBollingerUpper();
Check(typeof(VariableBollingerUpper).GetProperties().Single(p => p.IsDefined(typeof(HandlerParameter))).Name == "Width" && h.Width == 2, "Width only");
Check(h.Execute([], []).Count == 0, "empty");
Throws<ArgumentNullException>(() => h.Execute(null!, []));
Throws<ArgumentNullException>(() => h.Execute([], null!));
Throws<ArgumentException>(() => h.Execute([1], []));
Throws<ArgumentOutOfRangeException>(() => h.Execute(1, 2, 1));
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 2147483648d })
{
    Throws<OverflowException>(() => h.Execute([1], [x]));
    Throws<OverflowException>(() => h.Execute(1, x, 0));
}
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0, -1 })
{
    h.Width = x;
    Throws<ArgumentOutOfRangeException>(() => h.Execute([1], [2]));
    Throws<ArgumentOutOfRangeException>(() => h.Execute(1, 2, 0));
}
h.Width = 2;
var shortRow = h.Execute([100,106,108], [3,3,3]);
Check(shortRow.SequenceEqual([100d,103+2*Math.Sqrt(18),112.9933306645312]), "sample deviation during warmup");
Check(h.Execute([1,2,3,4], [-1,0,0.5,1.49]).SequenceEqual([1d,2,3,4]), "minimum one");
Check(h.Execute([10,14,16,19],[1,1,2.5,3.5]).SequenceEqual(h.Execute([10,14,16,19],[1,1,2,4])), "ties to even");
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var y = h.Execute([1,bad,3,4,5], [2,2,2,2,5]);
    Check(y[0]==1 && double.IsNaN(y[1]) && double.IsNaN(y[2]) && y[3]==3.5+Math.Sqrt(2) &&
          double.IsNaN(y[4]), "gap enters, leaves and re-enters");
}
var rng = new Random(4651);
var values = Enumerable.Range(0,1025).Select(i => 10000000000d + rng.Next(-160,160)/64d).ToArray();
double[] spans = values.Select((x,i) => i%7==0 ? int.MaxValue : rng.Next(-1,500)/2d).ToArray();
var result = h.Execute(values,spans);
var lower = new VariableBollingerLower();
var bottom = lower.Execute(values,spans);
Check(h.Execute([12,12,12],[2,2,2]).All(x=>x==12), "constant");
Check(h.Execute([21,21,21,21],[4,2,4,3]).All(x=>x==21), "constant with changing lengths");
for (int i=0; i<values.Length; i++)
{
    int m = Math.Min(i+1,Math.Max(1,Convert.ToInt32(spans[i])));
    var delta = values[(i+1-m)..(i+1)].Select(v => (decimal)(v-1e10)).ToArray();
    decimal mean = delta.Average();
    double sd = m==1 ? 0 : Math.Sqrt((double)(delta.Sum(v => (v-mean)*(v-mean))/(m-1)));
    Check(Math.Abs(result[i]-((double)mean+2*sd+1e10)) < 1e-5, $"independent reference {i}");
    Check(result[i] >= bottom[i] && Math.Abs((result[i]+bottom[i])/2 - (1e10+(double)mean)) < 1e-5, "symmetry");
    Check(h.Execute(values[..(i+1)],spans[..(i+1)])[^1] == result[i], "prefix");
    h.Execute(0,1,i);
    Check(h.Execute(values[i],spans[i],i) == result[i], "current bar replaced");
}
Check(h.Execute(123, 10, 0)==123 && h.Execute(123,10,1)==123, "new pass");
Check(h.Execute(129,2,1) == 126+2*Math.Sqrt(18), "update");
Check(h.Execute(144,3,2) == h.Execute([123,129,144], [10,2,3])[2], "append");
if (args.Length != 0)
{
    var cases = JsonSerializer.Deserialize<Original[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals })!;
    double worst = 0;
    foreach (var row in cases)
    {
        h.Width = row.width;
        var y = h.Execute(row.data,row.period);
        Check(y.Count == row.y.Length, row.name);
        lower.Width = row.width;
        var low = lower.Execute(row.data,row.period);
        for (int i=0; i<y.Count; i++)
        {
            Check(h.Execute(row.data[i],row.period[i],i).Equals(y[i]), row.name);
            Check(y[i] >= low[i], "band ordering");
            double diff = Math.Max(Math.Abs(y[i]-row.y[i]),Math.Abs(y[i]-row.scalar[i]));
            Check(diff <= Math.Max(1e-11, Math.Abs(y[i])*1e-14), $"{row.name} {i} {diff:R}");
            worst = Math.Max(diff,worst);
        }
    }
    Console.WriteLine($"{cases.Length} original cases, {cases.Sum(r=>r.y.Length)} values, max difference {worst:R}");
}
Console.WriteLine($"PASS: {checks} checks");

record Original(string name, double[] data, double[] period, double width, double[] y, double[] scalar);
