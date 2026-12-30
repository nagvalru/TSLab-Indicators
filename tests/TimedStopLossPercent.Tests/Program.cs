using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected)
{
    if (!value.Equals(expected) && !(double.IsFinite(value) && double.IsFinite(expected) &&
        Math.Abs(value - expected) <= Math.Abs(Math.BitIncrement(expected) - expected)))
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
var block = new TimedStopLossPercent();
Check(block.StopLoss, 0.1);
Check(block.StopLoss2, 0.3);
Check(block.StopLoss2Bars, 5);
Check(block.Execute(null, 5), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 12), 0);
Check(block.Execute(pos, 13), 49950);
Check(block.Execute(pos, 18), 49950);
Check(block.Execute(pos, 19), 49850);
Check(block.Execute(pos, 28), 0);

// Build each expected sequence by repeating two levels for known lengths.
// Run backwards as well, so no result can depend on the last call.
foreach (bool buy in new[] { true, false })
foreach (decimal entry in new[] { 50000m, 100m, 401.25m, 49021.5m, 0.00654m })
{
    state.Long = buy;
    state.Entry = (double)entry;
    decimal direction = buy ? -1 : 1;
    for (int first = 1; first <= 10; first++)
    for (int second = 1; second <= 10; second++)
    for (int n = 2; n <= 10; n++)
    {
        block.StopLoss = first / 10.0;
        block.StopLoss2 = second / 10.0;
        block.StopLoss2Bars = n;
        var expected = Enumerable.Repeat(0m, 13)
            .Concat(Enumerable.Repeat(entry * (1000 + direction * first) / 1000, n + 1))
            .Concat(Enumerable.Repeat(entry * (1000 + direction * second) / 1000, 14 - n))
            .Append(0m).ToArray();
        for (int i = 12; i <= 28; i++)
            Check(block.Execute(pos, i), (double)expected[i]);
        for (int i = 28; i >= 12; i--)
            Check(block.Execute(pos, i), (double)expected[i]);
    }
}

// Exercise both bounds after full round trips. At the same nominal
// setting typed values and accumulated steps must produce identical bits.
foreach (bool buy in new[] { true, false })
foreach (double price in new[] { 50000, 49041, 49021.5, 0.00654, 100.125 })
foreach (int start in new[] { 1, 3, 10 })
{
    state.Entry = price;
    state.Long = buy;
    block.StopLoss2Bars = 5;
    int tick = start;
    double step = start / 10.0;
    foreach (int target in new[] { 10, 1, start, 1, 10, start })
    {
        while (tick != target)
        {
            int move = Math.Sign(target - tick);
            tick += move;
            step += move * 0.1;
            var typed = new TimedStopLossPercent { StopLoss = tick / 10.0, StopLoss2 = tick / 10.0 };
            block.StopLoss = block.StopLoss2 = step;
            for (int i = 13; i < 28; i++)
            {
                if (block.Execute(pos, i) != typed.Execute(pos, i))
                    throw new Exception($"Panel step {step:R} at {tick} differs on bar {i}.");
                checks++;
            }
        }
    }
}

state.Long = true;
state.Entry = 100;
block.StopLoss = 0.12345;
block.StopLoss2 = 0.98765;
block.StopLoss2Bars = 3;
Check(block.Execute(pos, 16), 99.87655);
Check(block.Execute(pos, 17), 99.01235);
state.Entry = 50000;
state.Long = false;
var original = new TimedStopLossPercent();
if (original.Execute(pos, 18) != 50050 || original.Execute(pos, 19) != 50150)
    throw new Exception("Stop at a whole price must remain exact.");
checks += 2;
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    state.Entry = x;
    Check(block.Execute(pos, 13), double.NaN);
    Check(block.Execute(pos, 17), double.NaN);
}

state.Entry = 50000;
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity,
                               0.099999999999, 0, -1, 1.000000000001 })
{
    Invalid(() => new TimedStopLossPercent { StopLoss = bad }.Execute(pos, 13));
    Invalid(() => new TimedStopLossPercent { StopLoss2 = bad }.Execute(pos, 19));
}
foreach (int n in new[] { int.MinValue, 0, 1, 11, int.MaxValue })
    Invalid(() => new TimedStopLossPercent { StopLoss2Bars = n }.Execute(pos, 13));
Console.WriteLine($"TimedStopLossPercent passed {checks} checks.");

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
