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

var h = new VariablePeriodSum();
Check(!typeof(VariablePeriodSum).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "No handler parameters");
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
Check(h.Execute([2,1,1,3], [-1,0,0.5,1.49]).SequenceEqual([2d,1,1,3]), "minimum one");
Check(h.Execute([10,14,9,13],[1,1,2.5,3.5]).SequenceEqual([10d,14,23,46]), "ties to even");
Check(h.Execute([1,2,3,4],[3,3,3,3]).SequenceEqual([1d,3,6,9]), "short history");
Check(h.Execute([4,8,4],[1,1,int.MaxValue])[2] == 16, "large period");
Check(h.Execute([1000,..Enumerable.Repeat(100d,15)],Enumerable.Repeat(3d,16).ToArray()).Skip(3).All(v=>v==300), "drop old value");
Check(h.Execute([3,3,3,3,3],[1,2,3,1,5]).SequenceEqual([3d,6,9,3,15]),"constant and expanding window");
double[] extreme = [1e16,1,1,-1e16,1,1,1,1,1,1];
double[] sizes = [1,2,3,4,5,2,3,4,5,6];
double[] precise = [1e16,1e16,1e16+2,2,3,2,3,4,5,6];
Check(h.Execute(extreme,sizes).SequenceEqual(precise), "cancellation and expired large values");
for (int i=0; i<extreme.Length; i++)
    Check(h.Execute(extreme[i],sizes[i],i)==precise[i], "indexed cancellation");
var missing = h.Execute([double.NaN,1,2,3,4], [1,2,2,4,3]);
Check(double.IsNaN(missing[0]) && double.IsNaN(missing[1]) && missing[2]==3 && double.IsNaN(missing[3]) && missing[4]==9, "gap and recovery");
double Reference(double[] x, int i, double period)
{
    int m = Math.Min(i+1, Math.Max(1, Convert.ToInt32(period)));
    return x[(i+1-m)..(i+1)].Sum();
}

var many = Enumerable.Range(0,8193).Select(i=>(double)(i%11-4)).ToArray();
double[] spans = Enumerable.Range(0,many.Length).Select(i=>(double)(i%2==0?i+1:i/3+1)).ToArray();
var total = h.Execute(many,spans);
for (int i=0; i<many.Length; i+=31)
    Check(total[i]==Reference(many,i,spans[i]), "many distinct periods");
var rng = new Random(4545);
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
            if (row.name=="cancel") { Check(series[i]==precise[i], "corrected sum"); points++; continue; }
            Check(error < 1e-8 + 1e-12 * Math.Abs(series[i]), $"{row.name}, bar {i}, absolute difference {error:R}");
            worst = Math.Max(worst,error);
            points++;
        }
    }
    Console.WriteLine($"Both original overloads: {rows.Length} sets, {points} bars, max absolute difference outside cancellation case {worst:R}.");
}
Console.WriteLine($"VariablePeriodSum: {checks} checks passed.");
record Sample(string name, double[] data, double[] period, double[] y, double[] scalar);
