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
static ITrade Trade(TradeDirection side)
{
    var t = DispatchProxy.Create<ITrade, TestProxy>();
    ((TestProxy)(object)t).Read = (m, _) => m.Name switch
    {
        "get_Direction" => side,
        _ => throw new NotSupportedException(m.Name)
    };
    return t;
}
static ISecurity Source(params ITrade[][] trades)
{
    var source = DispatchProxy.Create<ISecurity, TestProxy>();
    var bars = new IDataBar[trades.Length];
    ((TestProxy)(object)source).Read = (m, args) => m.Name switch
    {
        "get_Bars" => bars,
        "GetTrades" => trades[(int)args[0]!],
        _ => throw new NotSupportedException(m.Name)
    };
    return source;
}
var block = new TradesCount();
try { block.Execute(null!); throw new Exception("null source"); }
catch (ArgumentNullException) { ++checks; }
Check(block.Execute(Source()).Count == 0, "Empty series");
var buy = Trade(TradeDirection.Buy);
var sell = Trade(TradeDirection.Sell);
var other = Trade(TradeDirection.Unknown);
var input = Source([buy, buy, sell], [], [other, sell, other], [buy], [other]);
Check(block.Execute(input).SequenceEqual([3d, 0, 3, 1, 1]), "All trades");
var unreadable = DispatchProxy.Create<ITrade, TestProxy>();
((TestProxy)(object)unreadable).Read = (m, _) => throw new Exception(m.Name);
Check(block.Execute(Source(Enumerable.Repeat(unreadable, 100000).ToArray()))[0] == 100000, "Count only");
var random = new Random(357);
var trades = new[] { buy, sell, other };
var rows = new ITrade[2048][];
var expected = new int[rows.Length];
for (int i = 0; i < rows.Length; i++)
{
    int n = random.Next(120);
    expected[i] = n;
    rows[i] = Enumerable.Range(0, n).Select(_ => trades[random.Next(3)]).ToArray();
}
var source = Source(rows);
var values = block.Execute(source);
Check(values.Count == rows.Length, "Series length");
var subtotals = Enum.GetValues<TradeDirection>()
    .Select(d => new TickCount { Direction = d }.Execute(source)).ToArray();
for (int i = 0; i < rows.Length; i++)
{
    Check(values[i] == expected[i], $"Number of records at {i}");
    Check(values[i] == subtotals.Sum(side => side[i]), $"Directional sum at {i}");
}
for (int n = 1; n <= 64; n++)
    Check(block.Execute(Source(rows[..n])).SequenceEqual(values.Take(n)), $"Prefix {n}");
foreach (int k in new[] { 0, 37, rows.Length - 1 })
{
    var old = rows[k];
    rows[k] = [..old, other];
    var revised = block.Execute(source);
    Check(revised.Select((x, i) => x == values[i] + (i == k ? 1 : 0)).All(x => x), "Single change");
    rows[k] = old;
    Check(block.Execute(source).SequenceEqual(values), "Restore");
}
Console.WriteLine($"TradesCount.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
