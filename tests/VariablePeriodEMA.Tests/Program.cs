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

var h = new VariablePeriodEMA();
Check(!typeof(VariablePeriodEMA).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "No handler parameters");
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
Check(h.Execute([1,2,3,4], [-1,0,0.5,1.49]).SequenceEqual([1d,2,3,4]), "minimum one");
Check(h.Execute([10,14,16,19],[1,1,2.5,3.5]).SequenceEqual(h.Execute([10,14,16,19],[1,1,2,4])), "ties to even");
Check(h.Execute([4,8],[1,int.MaxValue])[1] == 4 + 4.0 / 1073741824, "large period");
Check(h.Execute([1e150,1],[1,1])[1] == 1, "period one uses the input directly");
Check(h.Execute([1000,..Enumerable.Repeat(100d,15)],Enumerable.Repeat(3d,16).ToArray())[15] == 100.0274658203125, "earlier bars still matter");
Check(h.Execute([100,106,108,115,116,118],[2,2,2,4,4,2]).Zip(new[]{100,104,106.66666666666667,108.784,111.6704,116.91358024691358}).All(x=>Math.Abs(x.First-x.Second)<1e-12),"return to previous period");
Check(h.Execute([99,99,99],[3,4,10]).All(x=>x==99),"constant");
var missing = h.Execute([5,double.NaN,7,9],[3,3,1,4]);
Check(double.IsNaN(missing[1]) && missing[2]==7 && double.IsNaN(missing[3]), "missing price");
double Reference(double[] x, int i, double period)
{
    int n = Math.Max(1, Convert.ToInt32(period));
    if (n==1) return x[i];
    double y = x[0];
    for (int j=1; j<=i; j++) y += (2.0/(1.0+n))*(x[j]-y);
    return y;
}

var rng = new Random(4040);
for (int len = 1; len <= 120; len++)
{
    double[] data = Enumerable.Range(0,len).Select(i=>rng.NextDouble()*200-20).ToArray();
    double[] periods = data.Select(_=>rng.Next(-4,30)*0.5).ToArray();
    var full = h.Execute(data,periods);
    for (int i=0; i<len; i++)
    {
        double y = Reference(data,i,periods[i]);
        Check(y==full[i], "independent calculation");
        Check(h.Execute(data[..(i+1)],periods[..(i+1)])[i]==y,"prefix");
        h.Execute(-50, 7, i);
        h.Execute(900, periods[i], i);
        Check(h.Execute(data[i],periods[i],i)==y,"replace current bar");
    }
    int start = len / 2;
    data[start] = 9;
    for (int i=start; i<len; i++)
        Check(h.Execute(data[i],periods[i],i)==Reference(data,i,periods[i]),"rewind");
}
if (args.Length != 0)
{
    var rows = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]))!;
    int points = 0, differences = 0;
    foreach (var row in rows)
    {
        var series = h.Execute(row.data,row.period);
        Check(series.SequenceEqual(row.y),row.name);
        for (int i=0; i<series.Count; i++)
        {
            Check(h.Execute(row.data[i],row.period[i],i)==row.y[i],row.name);
            if (row.scalar[i]!=row.y[i]) differences++;
            points++;
        }
    }
    Console.WriteLine($"Original full series, both overloads: {rows.Length} sets, {points} bars, exact. Legacy scalar differences: {differences}.");
}
Console.WriteLine($"VariablePeriodEMA: {checks} checks passed.");
record Sample(string name, double[] data, double[] period, double[] y, double[] scalar);
