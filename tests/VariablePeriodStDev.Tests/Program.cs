using System.Reflection;
using System.Text.Json;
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

var h = new VariablePeriodStDev();
Check(!typeof(VariablePeriodStDev).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "No handler parameters");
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
Throws<ArgumentOutOfRangeException>(() => h.Execute(1, 2, -1));
Check(h.Execute([2,1,1,3], [-1,0,0.5,1.49]).All(y => y == 0), "minimum one");
Check(h.Execute([10,14,9,13],[1,1,2.5,3.5]).SequenceEqual(h.Execute([10,14,9,13],[1,1,2,4])), "ties to even");
Check(h.Execute([1,2,3,4],[3,3,3,3]).SequenceEqual([0d,Math.Sqrt(0.5),1,1]), "sample divisor during warmup");
Check(h.Execute([4,8,4],[1,1,int.MaxValue])[2] == Math.Sqrt(16.0/3), "large period");
Check(h.Execute([1000,..Enumerable.Repeat(100d,15)],Enumerable.Repeat(3d,16).ToArray()).Skip(3).All(v=>v==0), "drop old value");
Check(h.Execute([0.1,0.1,0.1],[3,4,10]).All(x=>x==0),"constant");
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var y = h.Execute([bad,1,2,3,4], [1,2,2,4,3]);
    Check(y[0]==0 && double.IsNaN(y[1]) && y[2]==Math.Sqrt(0.5) && double.IsNaN(y[3]) && y[4]==1, "window with missing value");
}
double Reference(double[] x, int i, double period)
{
    int m = Math.Min(i+1, Math.Max(1, Convert.ToInt32(period)));
    if (m == 1) return 0;
    var dx = x[(i+1-m)..(i+1)].Select(v=>v-x[i]).ToArray();
    double mu = dx.Average();
    return Math.Sqrt(dx.Sum(d=>(d-mu)*(d-mu))/(m-1));
}

var large = Enumerable.Range(0,512).Select(i=>1e10+Math.Sin(i/11.0)*0.1).ToArray();
var spans = Enumerable.Range(0,512).Select(i=>(double)(i%29==0 ? 500 : 1+i%60)).ToArray();
var centered = h.Execute(large,spans);
for (int i=0; i<large.Length; i++)
    Check(Math.Abs(centered[i]-Reference(large,i,spans[i])) < 1e-14, "large price, small spread");
var rng = new Random(4343);
for (int len = 1; len <= 120; len++)
{
    double[] data = Enumerable.Range(0,len).Select(i=>rng.NextDouble()*200-20).ToArray();
    double[] periods = data.Select(_=>rng.Next(-4,30)*0.5).ToArray();
    var full = h.Execute(data,periods);
    for (int i=0; i<len; i++)
    {
        double y = Reference(data,i,periods[i]);
        Check(Math.Abs(y-full[i]) < 1e-11, "independent calculation");
        Check(h.Execute(data[..(i+1)],periods[..(i+1)])[i]==full[i],"prefix");
        h.Execute(-50, 7, i);
        h.Execute(900, periods[i], i);
        Check(h.Execute(data[i],periods[i],i)==full[i],"replace current bar");
    }
    int start = len / 2;
    data[start] = 9;
    for (int i=start; i<len; i++)
        Check(Math.Abs(h.Execute(data[i],periods[i],i)-Reference(data,i,periods[i])) < 1e-11,"rewind");
}
if (args.Length != 0)
{
    var rows = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]))!;
    int points = 0;
    double worst = 0;
    foreach (var row in rows)
    {
        var series = h.Execute(row.data,row.period);
        Check(series.Count == row.y.Length,row.name);
        for (int i=0; i<series.Count; i++)
        {
            Check(h.Execute(row.data[i],row.period[i],i)==series[i],row.name);
            double error = Math.Max(Math.Abs(row.y[i]-series[i]), Math.Abs(row.scalar[i]-series[i]));
            Check(error < 1e-9, $"{row.name}, bar {i}, absolute difference {error:R}");
            worst = Math.Max(worst,error);
            points++;
        }
    }
    Console.WriteLine($"Both original overloads: {rows.Length} sets, {points} bars, max absolute error {worst:R}.");
}
Console.WriteLine($"VariablePeriodStDev: {checks} checks passed.");
record Sample(string name, double[] data, double[] period, double[] y, double[] scalar);
