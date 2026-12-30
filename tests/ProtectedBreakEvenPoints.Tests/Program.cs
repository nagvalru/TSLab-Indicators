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
var block = new ProtectedBreakEvenPoints();
Check(block.NoLoss, 100);
Check(block.StopLoss, 200);
Check(block.Profit, 400);
Check(block.Execute(null, 3), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 1), 0);
Check(block.Execute(pos, 100), 0);

foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    foreach (double entry in new[] { 50000, 999900, 1000000, 1000100, 5000000, 42.5, 200 })
    {
        state.Entry = entry;
        foreach (double loss in new[] { 10d, 200d, 500d, 118.125 })
        for (int p = 10; p <= 500; p += 10)
        for (int offset = 10; offset <= 200; offset += 10)
        {
            block.StopLoss = loss;
            block.Profit = p;
            block.NoLoss = offset;
            foreach (double v in new[] { 0, Math.BitDecrement((double)p), p,
                         Math.BitIncrement((double)p), p * 1.5 })
            {
                state.Excursion = v;
                Check(block.Execute(pos, 2), buy ? (v <= p ? entry - loss : entry + offset)
                    : (v <= p ? entry + loss : entry - offset));
            }
        }
    }

    state.Entry = 2000;
    block = new() { Profit = 115.125, NoLoss = 20.25 };
    // A wick can reach the activation level. A subsequent pullback
    // must not erase the earlier excursion or move the stop again.
    double best = 0;
    double[] path = { 5, 65, 110, 115.125, 45, 122, 325, 29, -70 };
    for (int i = 0; i < path.Length; ++i)
    {
        best = Math.Max(best, path[i]);
        state.Excursion = best;
        Check(block.Execute(pos, i + 2), i < 5 ? (buy ? 1800 : 2200) : buy ? 2020.25 : 1979.75);
    }
    foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        state.Excursion = invalid;
        Check(block.Execute(pos, 2), double.NaN);
        state.Excursion = 500;
        state.Entry = invalid;
        Check(block.Execute(pos, 2), double.NaN);
        state.Entry = 2000;
    }
}
foreach (double incorrect in new[] { 0, Math.BitDecrement(10d), Math.BitIncrement(500d), double.NaN, double.PositiveInfinity })
    Invalid(() => new ProtectedBreakEvenPoints { Profit = incorrect }.Execute(pos, 3));
foreach (double incorrect in new[] { -10, Math.BitDecrement(10d), Math.BitIncrement(200d), double.NaN, double.NegativeInfinity })
    Invalid(() => new ProtectedBreakEvenPoints { NoLoss = incorrect }.Execute(pos, 3));
foreach (double incorrect in new[] { 0, Math.BitDecrement(10d), Math.BitIncrement(500d), double.NaN, double.NegativeInfinity })
    Invalid(() => new ProtectedBreakEvenPoints { StopLoss = incorrect }.Execute(pos, 3));
Console.WriteLine($"Stop Loss with Break-Even Trigger: {checks} checks passed.");

public class Stub : DispatchProxy
{
    public double Entry, Excursion;
    public bool Long;
    protected override object Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_EntryBarNum" => 2,
        "get_EntryPrice" => Entry,
        "get_IsLong" => Long,
        "IsActiveForBar" => (int)args![0]! is >= 2 and < 100,
        "OpenMFE" => Excursion,
        _ => throw new NotSupportedException(m.Name)
    };
}
