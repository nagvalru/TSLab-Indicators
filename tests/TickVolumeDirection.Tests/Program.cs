using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}
const TradeDirection buy = TradeDirection.Buy, sell = TradeDirection.Sell;
static ITrade Trade(double price, double size, TradeDirection side = TradeDirection.Unknown)
{
    var t = DispatchProxy.Create<ITrade, TestProxy>();
    ((TestProxy)(object)t).Read = (m, _) => m.Name switch
    {
        "get_Direction" => side,
        "get_Quantity" => size,
        "get_Price" => price,
        _ => throw new NotSupportedException(m.Name)
    };
    return t;
}
static ISecurity Source(ITrade[][] trades, double lot = 1, object? description = null)
{
    var source = DispatchProxy.Create<ISecurity, TestProxy>();
    var bars = new IDataBar[trades.Length];
    ((TestProxy)(object)source).Read = (m, args) => m.Name switch
    {
        "get_Bars" => bars,
        "GetTrades" => trades[(int)args[0]!],
        "get_SecurityDescription" => description,
        "get_LotSize" => lot,
        _ => throw new NotSupportedException(m.Name)
    };
    return source;
}
var block = new TickVolumeDirection();
try { block.Execute(null!); throw new Exception("null source"); }
catch (ArgumentNullException) { ++checks; }
Check(block.Mode == 0 && block.Execute(Source([])).Count == 0, "Default mode and empty series");
var example = Source([[Trade(100, 40, buy), Trade(101, 50, sell), Trade(99, 60, buy)],
    [Trade(100, 20, sell)], [Trade(100, 1, buy)], [], [Trade(10, 4, buy), Trade(10, 4, sell)]]);
double nan = double.NaN;
double[][] want = [[-10, 0, 0, 0, 0], [-1.2, 0, 0, 0, 0], [5d/6, nan, nan, nan, nan],
    [1.2, nan, nan, nan, nan], [2, 0, nan, nan, 1], [0.5, nan, 0, nan, 1]];
for (int mode = -1; mode <= 6; mode++)
{
    block.Mode = mode;
    int index = mode is < 0 or > 5 ? 0 : mode;
    Check(block.Execute(example).SequenceEqual(want[index]) && block.Mode == index, $"Mode {mode}");
}
var desc = DispatchProxy.Create<IDataSourceSecurity, TestProxy>();
((TestProxy)(object)desc).Read = (m, _) => m.Name switch
{
    "get_LotTick" => 0.1d,
    _ => throw new NotSupportedException(m.Name)
};
ITrade[][] units = [[Trade(11, 100), Trade(12, 14.4), Trade(13, 14.4), Trade(9, 9.2)]];
Check(block.Execute(Source(units, 10, desc))[0] == 1.9, "Round each trade separately");
Check(block.Execute(Source(units, 10))[0] == 19.6, "Missing description");
foreach (var lower in new[] { 0.3, Math.BitIncrement(0.3), Math.BitDecrement(0.3) })
{
    var src = Source([[Trade(9, 9), Trade(10, 0.1), Trade(11, 0.2), Trade(10, lower)]]);
    block.Mode = 0;
    Check(Math.Sign(block.Execute(src)[0]) == Math.Sign(0.3 - lower), "Exact difference");
    block.Mode = 1;
    double x = block.Execute(src)[0];
    Check(lower == 0.3 ? x == 1 : lower > 0.3 ? x < -1 : x > 1, "Signed dominance");
}
var random = new Random(358);
var rows = new ITrade[2048][];
var expected = Enumerable.Range(0, 6).Select(_ => new double[rows.Length]).ToArray();
for (int i = 0; i < rows.Length; ++i)
{
    var n = random.Next(25);
    rows[i] = new ITrade[n];
    int a = 0, b = 0, buys = 0, sells = 0, previous = 0;
    for (int j = 0; j < n; ++j)
    {
        int price = random.Next(1, 5), size = random.Next(1, 100);
        var side = random.Next(3) switch { 0 => buy, 1 => sell, _ => TradeDirection.Unknown };
        rows[i][j] = Trade(price, size, side);
        if (side == buy) buys += size;
        if (side == sell) sells += size;
        if (j > 0 && price > previous) a += size;
        if (j > 0 && price < previous) b += size;
        previous = price;
    }
    expected[0][i] = a - b;
    expected[1][i] = Math.Min(a, b) == 0 ? 0 : (a < b ? -1d : 1d) * Math.Max(a, b) / Math.Min(a, b);
    expected[2][i] = b == 0 ? nan : (double)a / b;
    expected[3][i] = a == 0 ? nan : (double)b / a;
    expected[4][i] = sells == 0 ? nan : (double)buys / sells;
    expected[5][i] = buys == 0 ? nan : (double)sells / buys;
}
for (int mode = 0; mode < 6; ++mode)
{
    block.Mode = mode;
    var values = block.Execute(Source(rows));
    Check(values.Count == rows.Length, "Series length");
    for (int i = 0; i < rows.Length; ++i)
        Check(values[i].Equals(expected[mode][i]), $"Mode {mode}, bar {i}");
    Check(block.Execute(Source(rows[..73])).SequenceEqual(values.Take(73)), "Prefix");
}
Console.WriteLine($"TickVolumeDirection.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
