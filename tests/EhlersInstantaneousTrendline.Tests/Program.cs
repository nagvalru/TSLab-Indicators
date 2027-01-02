using TSLabIndicators;

var filter = new EhlersInstantaneousTrendline();
int checks = 0;
double maxError = 0;
void Check(bool test, string message)
{
    if (!test) throw new Exception(message);
    checks++;
}
Check(filter.Alpha == .07 && !filter.Trigger, "Defaults");
foreach (double bad in new[] { -1d, 0, 1.0000001, 1.01, double.PositiveInfinity, double.NaN })
{
    filter.Alpha = bad;
    try { filter.Execute([1, 2, 3]); throw new Exception("Invalid coefficient"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
static (decimal[],decimal[]) Reference(double[] source, decimal a)
{
    var x = source.Select(v => double.IsNaN(v) ? 0m : (decimal)v).ToArray();
    decimal[] y = new decimal[x.Length], signal = new decimal[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        y[i] = i < 2 ? x[i] :
            i < 8 ? (x[i] + 2 * x[i-1] + x[i-2]) / 4 :
            (a - a*a/4) * x[i] + a*a/2 * x[i-1] - (a - .75m*a*a)*x[i-2]
                + 2*(1-a)*y[i-1] - (1-a)*(1-a)*y[i-2];
        signal[i] = 2*y[i] - y[Math.Max(0,i-2)];
    }
    return (y,signal);
}
double[] data = Enumerable.Range(0, 400).Select(i =>
    i < 110 ? (i*41 % 29) * .125 + 100 : i < 175 ? 0 :
    i < 300 ? 50 : i == 350 ? double.NaN : 80 - (i%13)*.25).ToArray();
foreach (double a in Enumerable.Range(1,100).Select(v=>v/100d).Concat([.0001,.075,.1234]))
{
    var (trend, trigger) = Reference(data,(decimal)a);
    filter.Alpha = a;
    foreach (bool signal in new[] {false,true})
    {
        filter.Trigger = signal;
        var y = filter.Execute(data);
        var target = signal ? trigger : trend;
        Check(y.Count == data.Length, "Size");
        for (int i=0; i<y.Count; ++i)
        {
            double error = Math.Abs(y[i]-(double)target[i]);
            maxError = Math.Max(maxError,error);
            Check(error < 1e-8, $"Index {i} alpha {a} signal {signal} error {error}");
        }
        foreach (int n in new[] {0,1,2,3,7,8,9,10,11,101,399})
            Check(filter.Execute(data[..n]).SequenceEqual(y.Take(n)), "Prefix");
        foreach (double value in new[]{ 0d, 50, -1e308, 1e308, double.MaxValue })
            Check(filter.Execute(Enumerable.Repeat(value,100).ToArray()).All(x=>x==value), "Constant");
        double[] x = [1,1,1,1,1,1,1,1,1.1,1.2,1.1,1.1];
        var small = filter.Execute(x);
        var large = filter.Execute(x.Select(v=>v*1e308).ToArray());
        Check(large.Zip(small).All(v=>Math.Abs(v.First/1e308-v.Second)<1e-13),"Scale");
    }
}
foreach (bool signal in new[]{false,true})
{
    filter.Trigger = signal;
    filter.Alpha = .07;
    var baseline = filter.Execute(data);
    filter.Alpha = .075;
    Check(!filter.Execute(data).SequenceEqual(baseline),"Between steps");
    double setting = .07;
    foreach (int i in Enumerable.Range(1,100).Concat(Enumerable.Range(1,99).Reverse()))
    {
        if (i==1 && setting == .07) setting = .01;
        else setting += setting < i/100d ? .01 : -.01;
        filter.Alpha = setting;
        var stepped = filter.Execute(data);
        filter.Alpha = i/100d;
        Check(stepped.SequenceEqual(filter.Execute(data)), "Step correction " + i);
    }
    filter.Alpha = .07;
    Check(filter.Execute(data).SequenceEqual(baseline), "Restore");
}
Console.WriteLine($"ITrend passed {checks} checks. Maximum absolute error {maxError:G6}.");
