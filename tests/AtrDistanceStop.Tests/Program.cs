using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var stop = new AtrDistanceStop();
var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
state.Security = DispatchProxy.Create<ISecurity, Stub>();
var bars = (Stub)(object)state.Security;
int checks = 0;
double worst = 0;

void Check(double value, double expected, double tolerance = 0)
{
    double error = Math.Abs(value - expected);
    if (!double.IsFinite(error) || error > tolerance)
        throw new Exception($"Check {checks}: expected {expected:R}, got {value:R}");
    checks++;
    worst = Math.Max(worst, error);
}

void MustReject()
{
    try { stop.Execute(position, 2); }
    catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted.");
}

Check(stop.AtrPeriod, 200);
Check(stop.StopLossATR, 1);
Check(stop.Execute(null, 12), 0);
Check(stop.Execute(position, -1), 0);
Check(stop.Execute(position, 0), 0);
Check(stop.Execute(position, 2), 0);
for (int i = 0; i < 320; i++)
{
    double pivot = i < 13 ? 500 : i < 250 ? 530 : 450;
    bars.High.Add(pivot + 5 + i % 3);
    bars.Low.Add(pivot - 4 - i % 5);
    bars.Close.Add(pivot);
}
Check(stop.Execute(position, 0), 0);
Check(stop.Execute(position, 1), 489);
state.EntryBar = 2;
Check(stop.Execute(position, 1), 0);
state.EntryBar = 0;
state.Active = false;
Check(stop.Execute(position, 3), 0);
state.Active = true;
stop.AtrPeriod = 10;
Check(stop.Execute(position, 12), 488.1);
Check(stop.Execute(position, 13), 485.7);
Check(stop.Execute(position, 23), 487.9);

// Independent reference: three distances, decimal arithmetic. Work back
// through the history so the result cannot depend on the last invocation.
for (int length = 10; length <= 300; length += 10)
{
    stop.AtrPeriod = length;
    for (int i = 319; i > 0; i--)
    {
        decimal sum = 0;
        int n = Math.Min(i, length);
        for (int j = i; j > i - n; j--)
        {
            decimal h = (decimal)bars.High[j], l = (decimal)bars.Low[j];
            decimal c = (decimal)bars.Close[j - 1];
            sum += Math.Max(h - l, Math.Max(Math.Abs(h - c), Math.Abs(l - c)));
        }
        foreach (bool buy in new[] { true, false })
        {
            state.Long = buy;
            for (int k = 1; k <= 40; k++)
            {
                stop.StopLossATR = k / 20d;
                Check(stop.Execute(position, i), (double)(500m + (buy ? -1 : 1) * sum * k / (20 * n)), 1e-12);
            }
        }
    }
}

stop.AtrPeriod = 10;
state.Long = true;
double step = 1;
foreach (int target in new[] { 1, 40, 20 })
{
    int direction = Math.Sign(target - (int)Math.Round(step * 20));
    while (Math.Round(step * 20) != target)
    {
        step += direction * .05;
        stop.StopLossATR = step;
        Check(stop.Execute(position, 13), 500 - 14.3 * (Math.Round(step * 20) / 20));
    }
}
stop.StopLossATR = .12731;
Check(stop.Execute(position, 13), 500 - 14.3 * .12731);
foreach (double bad in new[] { 0, .049999, 2.00001, double.NaN, double.PositiveInfinity })
{
    stop.StopLossATR = bad;
    MustReject();
}
stop.StopLossATR = 1;
foreach (int bad in new[] { 9, 301 })
{
    stop.AtrPeriod = bad;
    MustReject();
}
stop.AtrPeriod = 10;
bars.Low[12] = double.NaN;
if (!double.IsNaN(stop.Execute(position, 12))) throw new Exception("Missing low");
Check(stop.Execute(position, 11), 487.9);
Check(stop.Execute(position, 23), 487.9);
bars.High[13] = double.PositiveInfinity;
if (!double.IsNaN(stop.Execute(position, 22))) throw new Exception("Infinite high");
bars.Close[317] = double.NaN;
if (!double.IsNaN(stop.Execute(position, 318))) throw new Exception("Missing previous close");
for (int i = 0; i < 320; i++)
    bars.High[i] = bars.Low[i] = bars.Close[i] = 500;
Check(stop.Execute(position, 13), 500);
bars.High[15] = bars.Low[15] = 570;
Check(stop.Execute(position, 15), 493);
Check(stop.Execute(position, 14), 500);
Console.WriteLine($"ATR Stop (SMA): {checks} checks passed, maximum absolute error {worst:R}");

public class Stub : DispatchProxy
{
    public ISecurity? Security;
    public bool Long = true, Active = true;
    public int EntryBar;
    public List<double> High = new(), Low = new(), Close = new();

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_EntryPrice" => 500d,
        "get_EntryBarNum" => EntryBar,
        "IsActiveForBar" => Active,
        "get_IsLong" => Long,
        "get_Security" => Security,
        "get_HighPrices" => High,
        "get_LowPrices" => Low,
        "get_ClosePrices" => Close,
        _ => throw new NotSupportedException(m.Name)
    };
}
