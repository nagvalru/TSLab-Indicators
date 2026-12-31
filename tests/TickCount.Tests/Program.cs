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
var block = new TickCount();
try { block.Execute(null!); throw new Exception("null source"); }
catch (ArgumentNullException) { ++checks; }
Check(block.Direction == TradeDirection.Unknown, "Default");
var buy = Trade(TradeDirection.Buy);
var sell = Trade(TradeDirection.Sell);
var other = Trade(TradeDirection.Unknown);
var input = Source([buy, buy, sell], [], [other, sell, other], [buy]);
Check(block.Execute(input).SequenceEqual([0d, 0, 2, 0]), "Unclassified only");
block.Direction = TradeDirection.Buy;
Check(block.Execute(input).SequenceEqual([2d, 0, 0, 1]), "Buys");
block.Direction = TradeDirection.Sell;
Check(block.Execute(input).SequenceEqual([1d, 0, 1, 0]), "Sells");
Check(block.Execute(Source(Enumerable.Repeat(sell, 100000).ToArray()))[0] == 100000, "Large bar");

var random = new Random(356);
var trades = new[] { buy, sell, other };
var directions = new[] { TradeDirection.Buy, TradeDirection.Sell, TradeDirection.Unknown };
var rows = new ITrade[2048][];
var expected = new int[rows.Length, 3];
for (int i = 0; i < rows.Length; i++)
{
    var bar = new List<ITrade>();
    for (int j = 0; j < trades.Length; j++)
    {
        expected[i, j] = random.Next(20);
        bar.AddRange(Enumerable.Repeat(trades[j], expected[i, j]));
    }
    rows[i] = bar.ToArray();
    random.Shuffle(rows[i]);
}
for (int j = 0; j < directions.Length; j++)
{
    block.Direction = directions[j];
    Check(block.Execute(Source()).Count == 0, "Empty series");
    var values = block.Execute(Source(rows));
    Check(values.Count == rows.Length, "Series length");
    for (int i = 0; i < rows.Length; i++)
        Check(values[i] == expected[i, j], $"{block.Direction} at {i}");
}
Console.WriteLine($"TickCount.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
