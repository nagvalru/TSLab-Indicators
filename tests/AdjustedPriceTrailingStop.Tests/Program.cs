using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Stub>();
var state = (Stub)(object)position;
var block = new AdjustedPriceTrailingStop();
int checks = 0;
void Check(double value, double expected)
{
    if (!value.Equals(expected))
        throw new Exception($"{checks} expected {expected:R}, got {value:R}");
    checks++;
}
void Invalid(Action test)
{
    try { test(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted.");
}
double Run(int i) => block.Execute(position, i);
Check(block.StopLoss, 150);
Check(block.TrailEnable, 50);
Check(block.TrailLoss, 50);
Check(block.UseCalcPrice ? 1 : 0, 0);
Check(block.Execute(null, 0), 0);
Check(Run(-1), 0);
Check(Run(0), 9850);
state.First = 2;
Check(Run(1), 0);
Check(Run(8), 0);
state.Stop = 10080;
state.Move = 120;
Check(Run(2), 10080);
state.Stop = double.NaN;
Check(Run(2), 10070);
state.Move = double.NaN;
Check(Run(2), 9850);
state.Stop = 10030;
state.Entry = double.NaN;
Check(Run(2), 10030);
state.Stop = 0;
Check(Run(2), 0);
state.Entry = 10000;
foreach (double x in new[] { -1d, 0, 9.99, 800.01, double.PositiveInfinity, double.NaN })
{
    block.TrailLoss = x;
    Invalid(() => Run(2));
    block.TrailLoss = 50;
    block.StopLoss = x;
    Invalid(() => Run(2));
    block.StopLoss = 150;
    block.TrailEnable = x;
    Invalid(() => Run(2));
    block.TrailEnable = 50;
}
block.StopLoss = 600.01;
Invalid(() => Run(2));
block.StopLoss = 150;
block.TrailEnable = 600.01;
Invalid(() => Run(2));

// Independent reference in price coordinates. The stub has no slippage,
// so the host returns the same price with either reference setting.
foreach (bool buy in new[] { true, false })
foreach (bool useCalc in new[] { false, true })
foreach (double loss in new[] { 10, 55.125, 150, 600 })
foreach (double threshold in Enumerable.Range(1, 60).Select(i => i * 10d).Append(50.125))
foreach (double gap in Enumerable.Range(1, 80).Select(i => i * 10d).Append(40.75))
{
    state.Long = buy;
    block.UseCalcPrice = useCalc;
    block.StopLoss = loss;
    block.TrailEnable = threshold;
    block.TrailLoss = gap;
    foreach (double move in new[] { 0, Math.BitDecrement(threshold), threshold, Math.BitIncrement(threshold), 120, 875.75 })
    {
        state.Move = move;
        double initial = buy ? 10000 - loss : 10000 + loss;
        double candidate = buy ? 10000 + (move - gap) : 10000 - (move - gap);
        double selected = initial;
        if (move > threshold && (buy ? candidate > initial : candidate < initial))
            selected = candidate;
        foreach (double stop in new[] { 0d, 9800, 9980, 10020, 10200 })
        {
            state.Stop = stop;
            bool tighter = stop != 0 && (buy ? stop > selected : stop < selected);
            Check(Run(5), tighter ? stop : selected);
        }
    }
}
Console.WriteLine($"Trailing stop checks passed: {checks}");

public class Stub : DispatchProxy
{
    public bool Long = true;
    public int First;
    public double Move, Stop, Entry = 10000;
    protected override object? Invoke(MethodInfo? m, object?[]? args)
    {
        int bar = args is { Length: > 0 } ? (int)args[0]! : 0;
        return m!.Name switch
        {
            "get_EntryBarNum" => First,
            "IsActiveForBar" => bar >= First && bar < 8,
            "get_IsLong" => Long,
            "get_EntryPrice" => Entry,
            "OpenMFE" => Move,
            "GetStop" => Stop,
            _ => throw new NotSupportedException(m.Name)
        };
    }
}
