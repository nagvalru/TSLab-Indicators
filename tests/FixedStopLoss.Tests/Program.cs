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
var block = new FixedStopLoss();
Check(block.StopLoss, 300);
Check(block.Execute(null, 5), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 12), 0);
Check(block.Execute(pos, 13), 49700);
Check(block.Execute(pos, 27), 49700);
Check(block.Execute(pos, 28), 0);

// No OpenMFE or average price is available from the stub. An attempt
// to query either would make these tests fail.
var reference = new TimedStopLoss();
foreach (bool buy in new[] { true, false })
foreach (decimal entry in new[] { 50000m, 100m, 401.25m, 300m, 123.375m, 0m, -100m })
{
    state.Long = buy;
    state.Entry = (double)entry;
    foreach (decimal distance in Enumerable.Range(1, 50).Select(x => x * 10m)
                 .Concat(new[] { 10.125m, 100.125m, 499.625m }))
    {
        block.StopLoss = (double)distance;
        reference.StopLoss = reference.StopLoss2 = (double)distance;
        decimal level = buy ? entry - distance : entry + distance;
        for (int i = 0; i < 50; i++)
        {
            double expected = i >= 13 && i < 28 ? (double)level : 0;
            Check(block.Execute(pos, i), expected);
            Check(block.Execute(pos, 40 - i), i > 12 && i <= 27 ? (double)level : 0);
            if (distance <= 200)
                Check(reference.Execute(pos, i), expected);
        }
    }
}

state.Long = true;
block.StopLoss = 300;
state.Entry = Math.BitIncrement(300);
Check(block.Execute(pos, 13), Math.ScaleB(1, -44));
state.Entry = Math.BitDecrement(300);
Check(block.Execute(pos, 13), -Math.ScaleB(1, -44));
foreach (double x in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    state.Entry = x;
    Check(block.Execute(pos, 13), double.NaN);
}
state.Entry = 50000;
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity,
                               Math.BitDecrement(10), 0, -1, Math.BitIncrement(500) })
    Invalid(() => new FixedStopLoss { StopLoss = bad }.Execute(pos, 13));
Console.WriteLine($"FixedStopLoss passed {checks} checks.");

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
