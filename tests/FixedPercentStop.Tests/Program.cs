using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected)
{
    if (!value.Equals(expected))
        throw new Exception($"Check {checks} expected {expected:R}, got {value:R}");
    checks++;
}
void Invalid(Action test)
{
    try { test(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted.");
}

var pos = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)pos;
var block = new FixedPercentStop();
Check(block.StopLoss, 0.2);
Check(block.Execute(null, 5), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 12), 0);
Check(block.Execute(pos, 13), 49900);
Check(block.Execute(pos, 27), 49900);
Check(block.Execute(pos, 28), 0);

// No OpenMFE or average price is available from the stub. An attempt
// to query either would make these tests fail.
var reference = new TimedStopLossPercent();
int comparisons = 0;
double worst = 0;
foreach (bool buy in new[] { true, false })
foreach (decimal entry in new[] { 50000m, 100m, 401.25m, 49021.5m, 0.00654m, 0m, -100m })
{
    state.Long = buy;
    state.Entry = (double)entry;
    foreach (decimal pct in Enumerable.Range(1, 12).Select(x => x / 20m)
                 .Concat(new[] { 0.05125m, 0.12345m, 0.5999m }))
    {
        block.StopLoss = (double)pct;
        reference.StopLoss = reference.StopLoss2 = (double)pct;
        decimal distance = Math.Abs(entry) * pct / 100;
        double level = (double)(buy ? entry - distance : entry + distance);
        for (int i = 0; i < 50; i++)
        {
            double expected = i >= 13 && i < 28 ? level : 0;
            double actual = block.Execute(pos, i);
            double diff = Math.Abs(actual - expected);
            if (!double.IsFinite(actual) || diff > 2 * Math.Abs(Math.BitIncrement(expected) - expected))
                throw new Exception($"Bar {i}, {buy}, entry {entry}, percent {pct}: {actual:R} vs {expected:R}");
            comparisons++;
            worst = Math.Max(worst, diff);
            Check(block.Execute(pos, 40 - i), i > 12 && i <= 27 ? block.Execute(pos, 13) : 0);
            if (entry > 0 && pct >= 0.1m)
                Check(reference.Execute(pos, i), actual);
        }
    }
}

state.Long = true;
state.Entry = -100;
block.StopLoss = 0.2;
Check(block.Execute(pos, 13), -100.2);
state.Long = false;
Check(block.Execute(pos, 13), -99.8);
state.Long = true;
state.Entry = 50000;
double setting = 0.2;
foreach (int target in new[] { 12, 1, 4 })
{
    int sign = Math.Sign(target - (int)Math.Round(setting * 20));
    while (Math.Round(setting * 20) != target)
    {
        setting += sign * 0.05;
        block.StopLoss = setting;
        double actual = block.Execute(pos, 13);
        block.StopLoss = Math.Round(setting * 20) / 20;
        Check(actual, block.Execute(pos, 13));
        Check(actual, 50000 - Math.Round(setting * 20) * 25);
    }
}
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    state.Entry = x;
    Check(block.Execute(pos, 13), double.NaN);
}
state.Entry = 50000;
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity,
                               0.049999999, 0, -1, 0.600000001 })
    Invalid(() => new FixedPercentStop { StopLoss = bad }.Execute(pos, 13));
Console.WriteLine($"FixedPercentStop passed {comparisons} decimal comparisons, max error {worst:R}, {checks} exact checks.");

public class Stub : DispatchProxy
{
    public double Entry = 50000;
    public bool Long = true;

    protected override object Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_EntryBarNum" => 13,
        "get_EntryPrice" => Entry,
        "get_IsLong" => Long,
        "IsActiveForBar" => (int)args![0]! is >= 13 and < 28,
        _ => throw new NotSupportedException(m.Name)
    };
}
