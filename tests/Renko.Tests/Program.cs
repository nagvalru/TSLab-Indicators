using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new Renko();
if ((object)block is not IBar2DoubleHandler || block.Range != 500 || typeof(Renko).GetProperties().Length != 1)
    throw new Exception("Interface or settings changed.");

static ISecurity Security(double[] close)
{
    var stub = DispatchProxy.Create<ISecurity, Quotes>();
    ((Quotes)(object)stub).Prices = close;
    return stub;
}

int checks = 0;
void Check(double step, double[] prices, double[] expected)
{
    block.Range = step;
    var copy = prices.ToArray();
    var actual = block.Execute(Security(prices));
    if (actual.Count != expected.Length || !copy.SequenceEqual(prices))
        throw new Exception("Wrong length or modified input.");
    for (int i = 0; i < expected.Length; i++)
    {
        checks++;
        if (!expected[i].Equals(actual[i]))
            throw new Exception($"Bar {i}: expected {expected[i]:R}, received {actual[i]:R}, close {prices[i]:R}, size {step:R}");
    }
}

Check(10, [], []);
Check(10, [100], [100]);
Check(10, [100, 110], [100, 100]);
Check(10, [100, 141, 141, 141], [100, 130, 130, 130]);
Check(10, [100, 116, 95, 94, 84], [100, 110, 100, 100, 90]);
Check(2, [53, 56, 50, 48, 52], [53, 55, 51, 49, 51]);
Check(50, [47474.3, 32639.3, 32599.3], [47474.3, 32674.3, 32624.3]);
Check(1.1, [10, Math.BitDecrement(11.65), 11.65, 12.75, Math.BitIncrement(10.55), 10.55], [10,10,11.1,12.2,12.2,11.1]);
Check(1, [0, -1.5, -2.5, 0, 0.5], [0, -1, -2, -1, 0]);
Check(50, [47474.3, 47606, 47606], [47474.3, 47574.3, 47574.3]);
Check(10, [double.NaN, 1, double.PositiveInfinity, 16, double.NaN], [double.NaN, 1, 1, 11, 11]);
Check(1, [0, 1000000000.5, -1000000000.5, 0], [0, 1000000000, -1000000000, -1]);
foreach (double invalid in new[]{double.NaN, double.PositiveInfinity, 0, -5, Math.BitDecrement(1), Math.BitIncrement(10000)})
{
    try { block.Range=invalid; block.Execute(Security([0,5])); throw new Exception("Invalid brick size accepted."); }
    catch (ArgumentOutOfRangeException) { }
}
foreach (double size in new[]{1, 1.25, 2.5, 10, 50, 500, 10000})
foreach (int sign in new[]{-1,1})
foreach (int n in new[]{1,2,7,10000})
{
    double edge = 100 + sign * (n + 0.5) * size;
    double inside = sign > 0 ? Math.BitDecrement(edge) : Math.BitIncrement(edge);
    double outside = sign > 0 ? Math.BitIncrement(edge) : Math.BitDecrement(edge);
    double level = 100 + sign * n * size;
    Check(size, [100, inside, edge, outside], [100, level - sign * size, level, level]);
    Check(size, [100, outside, edge, inside], [100, level, level, level]);
}

// Independent reference: step one brick at a time in decimal price units.
var rng = new Random(328);
foreach (decimal size in new[]{1m, 1.1m, 1.25m, 12.5m, 99.99m, 50m, 500m, 10000m})
{
    var series = new List<double>();
    var reference = new List<double>();
    decimal mid = 47474.3m;
    for (int i=0; i<10000; i++)
    {
        decimal price = i==0 ? mid : mid + rng.Next(-100,101)*size/10;
        while (price >= mid + 1.5m*size) mid += size;
        while (price <= mid - 1.5m*size) mid -= size;
        series.Add((double)price);
        reference.Add((double)mid);
    }
    foreach (int bars in new[]{1, 2, 20, 200, 10000})
        Check((double)size, series.Take(bars).ToArray(), reference.Take(bars).ToArray());
}
Console.WriteLine($"Renko Brick Midpoint passed {checks} bar checks.");

public class Quotes : DispatchProxy
{
    public double[] Prices { get; set; } = [];
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_ClosePrices" ? Prices : throw new Exception(method?.Name);
}
