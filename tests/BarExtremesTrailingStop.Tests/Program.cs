using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(double actual, double expected, bool exact = false)
{
    if (!double.IsFinite(actual) || (exact ? actual != expected : Math.Abs(actual - expected) > 1e-10))
        throw new Exception($"#{checks}: {actual:R} != {expected:R}");
    checks++;
}
void Invalid(Action f)
{
    try { f(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted");
}

var pos = DispatchProxy.Create<IPosition, PositionStub>();
var state = (PositionStub)(object)pos;
var security = DispatchProxy.Create<ISecurity, PriceStub>();
var bars = (PriceStub)(object)security;
state.Security = security;
var block = new BarExtremesTrailingStop();
Check(block.Execute(null, 12), 0);
Check(block.Execute(pos, -1), 0);
Check(block.Execute(pos, 1), 0);
Check(block.Execute(pos, 128), 0);
foreach (bool buy in new[] { true, false })
{
    state.Long = buy;
    int side = buy ? 1 : -1;
    double initial = 100 - side * .5;
    state.Stops = new double[128];
    bars.Low = Enumerable.Range(0,128).Select(i => 100 + i * .1).ToArray();
    bars.High = Enumerable.Range(0,128).Select(i => 100 - i * .1).ToArray();
    block = new();
    Check(block.Execute(pos, 5), initial);
    foreach (double threshold in new[] { .1, .2, .3, .4, .5, .6, .375 })
    {
        block.TrailEnable = threshold;
        foreach (double mfe in new[] { Math.BitDecrement(threshold), threshold, Math.BitIncrement(threshold) })
        {
            state.Mfe = mfe;
            Check(block.Execute(pos, 5), mfe > threshold ? 100 + side * .1 : initial);
        }
    }
    state.Mfe = 1;
    block.BarsCount = 1;
    Check(block.Execute(pos, 5), 100 + side * .4);
    block.BarsCount = 25;
    Check(block.Execute(pos, 2), 100);
    state.Stops[5] = 100 + side * .6;
    Check(block.Execute(pos, 5), state.Stops[5]);
    state.Stops[5] = 0;
    state.Mfe = 0;
    block.StopStep = .05;
    block.BarsForStopStep = 2;
    Check(block.Execute(pos, 5), initial);
    state.Stops[5] = initial;
    state.Stops[4] = Math.BitIncrement(initial);
    Check(block.Execute(pos, 5), initial);
    state.Stops[4] = initial;
    Check(block.Execute(pos, 5), initial * (1 + side * .0005));
    state.Mfe = 1;
    Check(block.Execute(pos, 5), 100 * (1 + side * .0005));

    // Feed the same settings by assignment and repeated control-pane steps.
    foreach (bool increasing in new[] { false, true })
    {
        double parameter = increasing ? .1 : .6;
        for (int i = 0; i < 6; i++, parameter += increasing ? .1 : -.1)
        {
            double direct = (increasing ? 1+i : 6-i) / 10d;
            state.Mfe = direct;
            state.Stops[5] = 0;
            block = new() { StopLoss = parameter, TrailEnable = parameter };
            Check(block.Execute(pos, 5), 100 - side * direct);
            state.Mfe = Math.BitIncrement(direct);
            Check(block.Execute(pos, 5), 100 + side * .1);
        }
        parameter = increasing ? 0 : .5;
        for (int i = 0; i <= 10; i++, parameter += increasing ? .05 : -.05)
        {
            state.Stops[5] = 100;
            var test = new BarExtremesTrailingStop { StopStep = parameter, BarsForStopStep = 1 };
            double a = test.Execute(pos, 5);
            test.StopStep = (increasing ? i : 10 - i) / 20d;
            Check(a, test.Execute(pos, 5), true);
        }
    }
    var random = new Random(263);
    bars.Low = Enumerable.Range(0,128).Select(_ => 100.9 + random.NextDouble() * 2).ToArray();
    bars.High = Enumerable.Range(0,128).Select(_ => 99.1 - random.NextDouble() * 2).ToArray();
    state.Stops = Enumerable.Range(0,128).Select(i => i < 3 || i % 23 == 0 ? 0 : 100 + side * (i / 9) * .2).ToArray();
    for (int count = 1; count <= 25; ++count)
    for (int hold = 0; hold <= 10; ++hold)
    {
        double adjustment = ((hold + count) % 11) * .05;
        block = new() { BarsCount = count, BarsForStopStep = hold, StopStep = adjustment };
        for (int i = 2; i < 128; i++)
        {
            state.Mfe = i % 4 == 0 ? .5 : .6;
            var candidates = new List<double> { initial };
            if (state.Mfe > .5)
            {
                var history = (buy ? bars.Low : bars.High).Take(i + 1).TakeLast(count + 1);
                candidates.Add(buy ? history.Min() : history.Max());
            }
            if (state.Stops[i] != 0) candidates.Add(state.Stops[i]);
            double price = buy ? candidates.Max() : candidates.Min();
            if (hold > 0 && state.Stops[i] != 0 && state.Stops.Take(i + 1).TakeLast(hold).Distinct().Count() == 1)
                price *= 1 + side * adjustment / 100;
            Check(block.Execute(pos, i), price);
        }
    }
    state.Mfe = 0;
}
// With no timed adjustment, a new stop can result solely from the
// oldest bar leaving the window. Mirror one OHLC series for both sides.
foreach (bool buy in new[] { true, false })
{
    double[] lows = [99.2, 99.3, 99.8, 100.1, 100.4, 100.5, 100.6, 100.7];
    double[] highs = [99.8, 100.1, 100.5, 100.8, 100.8, 100.8, 100.8, 100.8];
    bars.Low = buy ? lows : highs.Select(p => 200 - p).ToArray();
    bars.High = buy ? highs : lows.Select(p => 200 - p).ToArray();
    state.Long = buy;
    state.Stops = new double[8];
    int side = buy ? 1 : -1;
    foreach (var (delay, step) in new[] { (0, 0d), (0, .5), (1, 0d) })
    {
        block = new() { BarsCount = 4, BarsForStopStep = delay, StopStep = step };
        state.Mfe = .5;
        Check(block.Execute(pos, 2), 100 - side * .5);
        state.Mfe = .8;
        state.Stops[6] = 100 - side * .1;
        Check(block.Execute(pos, 5), 100 - side * .5);
        Check(block.Execute(pos, 6), state.Stops[6]);
        Check(block.Execute(pos, 7), 100 + side * .1);
        // Re-evaluate the same window without a working stop.
        state.Stops[6] = 0;
        Check(block.Execute(pos, 6), 100 - side * .2);
        // A corrected bar outside the window must not move this stop.
        var prices = buy ? bars.Low : bars.High;
        double original = prices[2];
        prices[2] = 100 - side * .6;
        Check(block.Execute(pos, 6), 100 - side * .5);
        Check(block.Execute(pos, 7), 100 + side * .1);
        prices[2] = original;
    }
}
foreach (var invalid in new BarExtremesTrailingStop[] {
    new() { StopLoss = .099999 }, new() { StopStep = .500001 }, new() { StopStep = -.00001 },
    new() { TrailEnable = double.NaN }, new() { TrailEnable = .601 },
    new() { BarsCount = 0 }, new() { BarsForStopStep = -1 }
}) Invalid(() => invalid.Execute(pos, 5));
Console.WriteLine($"Bar Extremes Trailing Stop: {checks} checks passed.");

public class PositionStub : DispatchProxy
{
    public ISecurity Security = null!;
    public double[] Stops = new double[128];
    public double Mfe;
    public bool Long;
    protected override object Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_EntryBarNum" => 2, "get_EntryPrice" => 100d,
        "get_IsLong" => Long, "get_Security" => Security,
        "IsActiveForBar" => (int)args![0]! is >= 2 and < 128,
        "GetStop" => Stops[(int)args![0]!], "OpenMFEPct" => Mfe,
        _ => throw new NotSupportedException(m.Name)
    };
}
public class PriceStub : DispatchProxy
{
    public double[] Low = [], High = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_LowPrices" => Low, "get_HighPrices" => High,
        _ => throw new NotSupportedException(m.Name)
    };
}
