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
var block = new ProtectedBreakEvenPercent();
Check(block.NoLoss, 0.1);
Check(block.Profit, 0.3);
Check(block.StopLoss, 0.2);
Check(block.Execute(null, 3), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 1), 0);
Check(block.Execute(pos, 100), 0);

foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    foreach (double entry in new[] { 50000, 48000, 1000000, 1000100, 5000000, 42.5 })
    {
        state.Entry = entry;
        for (int p = 20; p <= 100; p += 5)
        for (int d = 5; d <= 20; d += 5)
        for (int r = 5; r <= 60; r += 5)
        {
            double threshold = p / 100d;
            double initial = (double)((decimal)entry * (10000 + (buy ? -r : r)) / 10000);
            double stop = (double)((decimal)entry * (10000 + (buy ? d : -d)) / 10000);
            foreach (double v in new[] { 0, Math.BitDecrement(threshold), threshold,
                         Math.BitIncrement(threshold), threshold * 1.5 })
            {
                state.Excursion = v;
                double exact = (double)((decimal)entry * p / 10000);
                state.Delta = v > threshold ? Math.BitIncrement(exact) : exact;
                foreach (int dir in new[] { -1, 0, 1 })
                {
                    block.Profit = Walk(p, dir, 20, 100);
                    block.NoLoss = Walk(d, dir, 5, 20);
                    block.StopLoss = Walk(r, -dir, 5, 60);
                    double actual = block.Execute(pos, 2);
                    if (v <= threshold)
                        Near(actual, initial);
                    else
                        Near(actual, stop);
                }
            }
        }
    }

    state.Entry = 50000;
    block = new() { Profit = 0.3175, NoLoss = 0.1075, StopLoss = 0.1775 };
    double best = 0;
    double[] path = { 0, 0.27, 0.3175, 0.09, 0.3176, 0.75, -0.5 };
    for (int i = 0; i < path.Length; ++i)
    {
        best = Math.Max(best, path[i]);
        state.Excursion = best;
        Check(block.Execute(pos, i + 2), i < 4 ? (buy ? 49911.25 : 50088.75) : buy ? 50053.75 : 49946.25);
    }

    foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        state.Excursion = invalid;
        Check(block.Execute(pos, 2), double.NaN);
        state.Excursion = 0.5;
        state.Entry = invalid;
        Check(block.Execute(pos, 2), double.NaN);
        state.Entry = 50000;
    }
}

// The two decimal touches occur on real BTCUSDT bars. Test the
// adjacent quote on each side as well as a full tick beyond the level.
foreach (var (buy, price, highOrLow) in new[] { (false, 47660d, 47421.7), (true, 47980d, 48219.9) })
{
    state.Long = buy;
    state.Entry = price;
    block = new() { Profit = 0.5 };
    foreach (double quote in new[] { Math.BitDecrement(highOrLow), highOrLow,
                 Math.BitIncrement(highOrLow), highOrLow - 0.1, highOrLow + 0.1 })
    {
        double delta = Math.Abs(quote - price);
        foreach (double move in new[] { delta / price * 100, delta * 100 / price })
        {
            state.Excursion = move;
            state.Delta = delta;
            if (buy ? quote > highOrLow : quote < highOrLow)
                Near(block.Execute(pos, 2), price + (buy ? 47.98 : -47.66));
            else
                Near(block.Execute(pos, 2), price + (buy ? -95.96 : 95.32));
        }
    }
}

// A scale-in changes the MFE basis, but not the original entry for the offset.
state.Entry = 47600;
state.Basis = 47660;
state.Long = false;
state.Delta = 47660d - 47421.7;
state.Excursion = state.Delta * 100 / 47660;
Near(block.Execute(pos, 13), 47695.2);
state.Delta = 47660d - 47421.6;
state.Excursion = state.Delta * 100 / 47660;
Near(block.Execute(pos, 14), 47552.4);

foreach (double incorrect in new[] { 0, 0.2 - 1e-14, 1 + 1e-14, double.NaN, double.PositiveInfinity })
    Invalid(() => new ProtectedBreakEvenPercent { Profit = incorrect }.Execute(pos, 3));
foreach (double incorrect in new[] { -10, 0.05 - 1e-14, 0.2 + 1e-14, double.NaN, double.NegativeInfinity })
    Invalid(() => new ProtectedBreakEvenPercent { NoLoss = incorrect }.Execute(pos, 3));

foreach (double incorrect in new[] { -1, 0.05 - 1e-14, 0.60 + 1e-14, double.NaN, double.PositiveInfinity })
    Invalid(() => new ProtectedBreakEvenPercent { StopLoss = incorrect }.Execute(pos, 3));

// An excursion can decrease after a conditional entry. Calculate from
// the supplied bar, even if a later bar has already been requested.
state.Entry = state.Basis = 48020;
block = new();
foreach (var (index, move, expected) in new[]
{
    (3, 0.24427321949188446, 48116.04),
    (2, 0.31216159933361404, 47971.98),
    (3, 0.24427321949188446, 48116.04)
})
{
    state.Excursion = move;
    Near(block.Execute(pos, index), expected);
}

static double Walk(int target, int direction, int min, int max)
{
    if (direction == 0) return target / 100d;
    int start = direction > 0 ? min : max;
    double value = start / 100d;
    for (int i = start; i != target; i += direction * 5)
        value += direction * 0.05;
    return value;
}

void Near(double value, double expected)
{
    if (!(Math.Abs(value - expected) <= Math.BitIncrement(expected) - expected))
        throw new Exception($"Expected {expected:R}, got {value:R}");
    checks++;
}

Console.WriteLine($"Percentage Stop with Break-Even Trigger: {checks} checks passed.");

public class Stub : DispatchProxy
{
    public double Entry, Excursion, Delta, Basis;
    public bool Long;
    protected override object Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_EntryBarNum" => 2,
        "get_EntryPrice" => Entry,
        "get_IsLong" => Long,
        "IsActiveForBar" => (int)args![0]! is >= 2 and < 100,
        "OpenMFEPct" => Excursion,
        "OpenMFE" => Delta,
        "GetBalancePrice" => Basis == 0 ? Entry : Basis,
        _ => throw new NotSupportedException(m.Name)
    };
}
