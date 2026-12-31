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
static IQueueData Level(double price, double size)
{
    var t = DispatchProxy.Create<IQueueData, TestProxy>();
    ((TestProxy)(object)t).Read = (m, _) => m.Name switch
    {
        "get_Price" => price,
        "get_Quantity" => size,
        _ => throw new NotSupportedException(m.Name)
    };
    return t;
}

var block = new MaxQueueQty();
Check(!block.AskZone && block.RowCount == 10, "Defaults");
foreach (int n in new[] { int.MinValue, -1, 0 })
{
    try { block.RowCount = n; throw new Exception("Invalid depth"); }
    catch (ArgumentOutOfRangeException) { Check(block.RowCount == 10, "Depth unchanged"); }
}
try { block.Execute(null!); throw new Exception("Null source"); }
catch (ArgumentNullException) { ++checks; }
var sec = DispatchProxy.Create<ISecurity, TestProxy>();
IDataBar[] bars = [];
IQueueData[]? bids = null, asks = null;
int calls = 0;
((TestProxy)(object)sec).Read = (m, args) =>
{
    if (m.Name == "get_Bars") return bars;
    Check(m.Name == (block.AskZone ? "GetSellQueue" : "GetBuyQueue"), "Selected side");
    Check((int)args[0]! == bars.Length - 1, "Last input bar");
    calls++;
    return block.AskZone ? asks : bids;
};
void Expect(double price)
{
    calls = 0;
    var series = block.Execute(sec);
    Check(series.Count == bars.Length && series.All(v => v == price), $"Level {price}");
    Check(calls == (bars.Length == 0 ? 0 : 1), "Read once");
}
Expect(0);
bars = new IDataBar[5];
Expect(0);
bids = [];
Expect(0);
bids = [Level(100, 5), Level(99, 20), Level(98, 20), Level(97, 50)];
asks = [Level(101, 12), Level(102, 7), Level(103, 14), Level(104, 14)];
Expect(97);
block.RowCount = 3;
Expect(99);
block.RowCount = 1;
Expect(100);
block.AskZone = true;
block.RowCount = 2;
Expect(101);
block.RowCount = int.MaxValue;
Expect(103);
block.AskZone = false;
var previous = block.Execute(sec);
bids[0] = Level(100, 51);
Expect(100);
Check(previous.All(v => v == 97), "Do not mutate previous output");
bids = [Level(1, 0), Level(2, -1), Level(3, double.NaN), Level(4, double.PositiveInfinity)];
Expect(0);
bids = [Level(double.NaN, 10), Level(-2, 1)];
Expect(-2);
foreach (double volume in new[] { Math.BitDecrement(20), 20d, Math.BitIncrement(20) })
{
    bids = [Level(99, 20), Level(98, volume)];
    Expect(volume > 20 ? 98 : 99);
}
var rng = new Random(359);
for (int i = 0; i < 2048; ++i)
{
    block.AskZone = i % 2 == 0;
    block.RowCount = rng.Next(1, 65);
    bars = new IDataBar[rng.Next(1, 125)];
    var rows = Enumerable.Range(0, rng.Next(65)).Select(k =>
        (Price: block.AskZone ? 101 + k : 100 - k, Size: rng.Next(12))).ToArray();
    var levels = rows.Select(x => Level(x.Price, x.Size)).ToArray();
    if (block.AskZone) asks = levels;
    else bids = levels;
    var expected = rows.Take(block.RowCount).Where(x => x.Size > 0)
        .OrderByDescending(x => x.Size).FirstOrDefault();
    Expect(expected.Price);
}
Console.WriteLine($"MaxQueueQty.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
