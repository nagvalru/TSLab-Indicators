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

var h = new VariablePeriodRSI();
Check(!typeof(VariablePeriodRSI).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "No handler parameters");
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
Check(h.Execute([2,1,1,3], [-1,0,0.5,1.49]).SequenceEqual([100d,0,100,100]), "minimum one");
Check(h.Execute([10,14,9,13],[1,1,2.5,3.5]).SequenceEqual(h.Execute([10,14,9,13],[1,1,2,4])), "ties to even");
Check(h.Execute([4,8,4],[1,1,int.MaxValue])[2] is > 49.999 and < 50.0, "avoid integer overflow in the EMA coefficient");
Check(h.Execute([1000,..Enumerable.Repeat(100d,15)],Enumerable.Repeat(3d,16).ToArray())[15] == 0, "earlier bars still matter");
Check(h.Execute([100,106,102,105,105,109],[2,2,2,4,4,2]).Zip(new[]{100,100,33.33333333333333,68.25396825396825,68.25396825396825,96.7479674796748}).All(x=>Math.Abs(x.First-x.Second)<1e-12),"return to previous period");
Check(h.Execute([99,99,99],[3,4,10]).All(x=>x==100),"constant");
Check(h.Execute([100,102,101,101],[3,3,3,3]).SequenceEqual([100d,100,50,50]),"equal positive averages");
Check(h.Execute([100,100,100,100,102,101,101],[3,3,3,3,3,3,3]).SequenceEqual([100d,100,100,100,100,50,50]),"balance after a flat start");
Check(h.Execute([100,102,101.00000000001],[3,3,3])[2] > 50, "near equality");
Check(h.Execute([5,4,double.NaN,7,9],[3,3,3,3,3]).SequenceEqual([100d,0,0,0,94.11764705882354]), "undefined changes");
// Cumulative RSI: the sum of three readings must remain stable when
// both EMA components decay for hundreds of bars without a price change.
void CheckAccumulatedRsi()
{
    var rsi = new VariablePeriodRSI();
    var sum = new VariablePeriodSum();
    double[] x = [50, 51, 50, 49, .. Enumerable.Repeat(53d, 1196), 52, 53];
    double[] n = Enumerable.Repeat(2d, x.Length).ToArray();
    double[] k = Enumerable.Repeat(3d, x.Length).ToArray();
    var fast = rsi.Execute(x, n);
    var total = sum.Execute(fast, k);
    // EMA weights 1,3,9,27 for +1,-1,-1,+4. Gains = 109, losses = 12.
    double expected = 100.0 * 109 / 121;
    for (int i = 0; i < x.Length; ++i)
    {
        double f = rsi.Execute(x[i], n[i], i);
        double value = sum.Execute(f, k[i], i);
        Check(f == fast[i] && value == total[i], "accumulated RSI per bar");
        if (i >= 4 && i < 1200) Check(Math.Abs(f - expected) < 1e-12, "flat RSI");
        if (i >= 6 && i < 1200) Check(Math.Abs(value - 3 * expected) < 1e-12, "flat sum");
    }
    Check(fast[1200] == 0 && Math.Abs(fast[1201] - 75) < 1e-12, "new movement");
    Check(rsi.Execute(51, 2, 1190) == 0 && rsi.Execute(53, 2, 1190) == fast[4], "replay flat");
    n[1190] = 3;
    Check(Math.Abs(rsi.Execute(x, n)[1190] - 100d * 33 / 39) < 1e-12, "select period during pause");
    n[1190] = 2;
    double[] balanced = [.. Enumerable.Repeat(100d,230),103,102,102,102,105,104,104,104];
    var readings = rsi.Execute(balanced, n[..balanced.Length]);
    var sums = sum.Execute(readings, k[..balanced.Length]);
    Check(Math.Abs(sums[237] - 150) < 1e-12, "three balanced readings");
    foreach (var missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        double[] gaps = [10, 9, 10, missing, 12, 11, 12];
        var y = rsi.Execute(gaps, n[..7]);
        Check(y[2] == y[3] && y[3] == y[4] && y[5] < y[4] && y[6] > y[5], "missing changes");
    }
}
CheckAccumulatedRsi();

double Reference(double[] x, int i, double period)
{
    int n = Math.Max(1, Convert.ToInt32(period));
    double Average(int sign)
    {
        double y = 0;
        for (int j=1; j<=i; j++)
        {
            double change = Math.Max(0, sign*(x[j]-x[j-1]));
            y = n == 1 ? change : y + 2.0/(1.0+n)*(change-y);
        }
        return y;
    }
    double u = Average(1), d = Average(-1);
    return d == 0 ? 100 : 100 - 100/(1+u/d);
}

var rng = new Random(4242);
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
        Check(series.Count==row.y.Length,row.name);
        for (int i=0; i<series.Count; i++)
        {
            double expected = Reference(row.data, i, row.period[i]);
            Check(series[i]==expected && h.Execute(row.data[i],row.period[i],i)==expected,row.name);
            Check(row.y[i]==expected || (row.y[i]==0 && expected==50),row.name);
            if (row.scalar[i]!=row.y[i]) differences++;
            points++;
        }
    }
    Console.WriteLine($"Corrected RSI, both overloads: {rows.Length} sets, {points} bars, exact. Legacy scalar differences: {differences}.");
}
Console.WriteLine($"VariablePeriodRSI: {checks} checks passed.");
record Sample(string name, double[] data, double[] period, double[] y, double[] scalar);
