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
var block = new TimedStopLoss();
Check(block.StopLoss, 200);
Check(block.StopLoss2, 400);
Check(block.StopLoss2Bars, 5);
Check(block.Execute(null, 5), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 12), 0);
Check(block.Execute(pos, 13), 49800);
Check(block.Execute(pos, 18), 49800);
Check(block.Execute(pos, 19), 49600);
Check(block.Execute(pos, 28), 0);

// Build each expected sequence by repeating two levels for known lengths.
// Run backwards as well, so no result can depend on the last call.
foreach (bool buy in new[] { true, false })
foreach (decimal entry in new[] { 50000m, 100m, 401.25m })
{
    state.Long = buy;
    state.Entry = (double)entry;
    decimal direction = buy ? -1 : 1;
    for (int first = 10; first <= 200; first += 10)
    for (int second = 10; second <= 400; second += 10)
    for (int n = 2; n <= 10; n++)
    {
        block.StopLoss = first;
        block.StopLoss2 = second;
        block.StopLoss2Bars = n;
        var expected = Enumerable.Repeat(0m, 13)
            .Concat(Enumerable.Repeat(entry + direction * first, n + 1))
            .Concat(Enumerable.Repeat(entry + direction * second, 14 - n))
            .Append(0m).ToArray();
        for (int i = 12; i <= 28; i++)
            Check(block.Execute(pos, i), (double)expected[i]);
        for (int i = 28; i >= 12; i--)
            Check(block.Execute(pos, i), (double)expected[i]);
    }
}

state.Long = true;
state.Entry = 100;
block.StopLoss = 100.125;
block.StopLoss2 = 10.25;
block.StopLoss2Bars = 3;
Check(block.Execute(pos, 16), -0.125);
Check(block.Execute(pos, 17), 89.75);
state.Entry = 100.125;
Check(block.Execute(pos, 13), 0);
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    state.Entry = x;
    Check(block.Execute(pos, 13), double.NaN);
    Check(block.Execute(pos, 17), double.NaN);
}

state.Entry = 50000;
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity,
                               Math.BitDecrement(10), 0, -1, Math.BitIncrement(400) })
{
    Invalid(() => new TimedStopLoss { StopLoss = bad }.Execute(pos, 13));
    Invalid(() => new TimedStopLoss { StopLoss2 = bad }.Execute(pos, 19));
}
Invalid(() => new TimedStopLoss { StopLoss = Math.BitIncrement(200) }.Execute(pos, 13));
foreach (int n in new[] { int.MinValue, 0, 1, 11, int.MaxValue })
    Invalid(() => new TimedStopLoss { StopLoss2Bars = n }.Execute(pos, 13));
Console.WriteLine($"TimedStopLoss passed {checks} checks.");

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
