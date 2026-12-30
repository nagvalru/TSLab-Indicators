using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Fixture>();
var f = (Fixture)position;
int count = 0;
void Check(double value, double expected)
{
    count++;
    if (!double.IsFinite(value) || Math.Abs(value - expected) > 2e-10)
        throw new Exception($"Case {count}: expected {expected:R}, got {value:R}");
}
void Reject(Action action)
{
    try { action(); }
    catch (ArgumentException) { count++; return; }
    throw new Exception("Invalid step accepted");
}

var s = new SteppedStop();
Check(s.Execute(null, 0), 0);
Check(s.Execute(position, -1), 0);
Check(s.Execute(position, 1), 0);
Check(s.Execute(position, 100000), 0);
foreach (bool buy in new[] { true, false })
{
    f.Long = buy;
    int side = buy ? 1 : -1;
    f.Entry = 50000;
    foreach (var profit in new[] { -5, 0, Math.BitDecrement(100d), 100, Math.BitIncrement(100d), 499, 500, 930 })
    {
        f.Profit = profit;
        double offset = profit >= 500 ? 0 : profit >= 100 ? -200 : -500;
        Check(s.Execute(position, 3), 50000 + side * offset);
    }
    f.Entry = 100;
    f.Profit = 5;
    s = new SteppedStop { BaseStop = -10, Profit1 = 10, Stop1 = 2, Profit2 = 0 };
    Check(s.Execute(position, -10, 10, 2, 3), 100 - side * 10);
    Check(s.Execute(position, -10, 4, 2, 4), 100 + side * 2);
    Check(s.Execute(position, 3), 100 - side * 10);
    s.Profit1 = 4;
    Check(s.Execute(position, 4), 100 + side * 2);
    f.Stop = 100 + side * 5;
    Check(s.Execute(position, 5), f.Stop);
    Check(s.Execute(position, -10, 6, 3, 5), f.Stop);
    Check(s.Execute(position, double.NaN, 1, 0, 5), f.Stop);
    f.Stop = 0;
    Check(s.Execute(position, double.NaN, 1, 0, 5), 0);
    Check(s.Execute(position, -4, 0, 1, 0, 0, 5), 100 - side * 4);
    Check(s.Execute(position, -4, 3, 2, 3, 3, 5), 100 + side * 3);
    Reject(() => s.Execute(position, -5, 1, 0, 2, -1, 5));
    Reject(() => s.Execute(position, -5, 2, 0, 1, 2, 5));
    Reject(() => s.Execute(position, -5, -1, 0, 5));
    Reject(() => s.Execute(position, -5, 1, 5));
    Reject(() => s.Execute(position, -5, 1, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6, 0, 5));
    foreach (bool pct in new[] { false, true })
    {
        f.Entry = 250;
        s = new SteppedStop { BaseStop=-1, Profit1=.1, Stop1=0, Profit2=.2, Stop2=.1,
            Profit3=.3, Stop3=.2, Profit4=.4, Stop4=.3, Profit5=.5, Stop5=.4,
            Profit6=.6, Stop6=.5, Profit7=.7, Stop7=.6, UsePct=pct };
        var thresholds = new[] { .1, .2, .3, .4, .5, .6, .7 };
        double[] stops = [-1, 0, .1, .2, .3, .4, .5, .6];
        var cases = thresholds.SelectMany(n => new[]{Math.BitDecrement(n),n,Math.BitIncrement(n)})
            .Concat(new[]{0d,0d,1000d,-100d,0.41d,0d});
        foreach (var n in cases)
        {
            f.Profit = pct ? -500 : n;
            f.Pct = pct ? n : -500;
            double mult = pct ? 2.5 : 1;
            int hit = thresholds.Count(t => n >= t);
            Check(s.Execute(position, 6), 250 + side * mult * stops[hit]);
            for (int pairs = 0; pairs <= 5; pairs++)
            {
                double[] row = thresholds.Take(pairs).SelectMany((t, i) => new[] { t, stops[i+1] }).Append(6d).ToArray();
                Check(s.Execute(position, -1, row), 250 + side * mult * stops[Math.Min(pairs, hit)]);
            }
        }
        f.Profit = f.Pct = double.NaN;
        Check(s.Execute(position, 5), 0);
        f.Stop = 250;
        Check(s.Execute(position, 5), 250);
        f.Stop = 0;
    }
    s = new SteppedStop();
}
Console.WriteLine($"Stepped Stop: {count} checks passed.");

public class Fixture : DispatchProxy
{
    public double Entry, Profit, Pct, Stop;
    public bool Long;
    protected override object Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
        "get_EntryBarNum" => 2,
        "get_EntryPrice" => Entry,
        "get_IsLong" => Long,
        "IsActiveForBar" => (int)args![0]! is >= 2 and < 100000,
        "GetStop" => Stop,
        "OpenProfit" => Profit,
        "OpenProfitPct" => Pct,
        _ => throw new NotSupportedException(method.Name)
    };
}
