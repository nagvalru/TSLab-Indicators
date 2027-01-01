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

var block = new QDelta();
try { block.Execute(null!); throw new Exception("Null source"); }
catch (ArgumentNullException) { ++checks; }
var sec = DispatchProxy.Create<ISecurity, TestProxy>();
IDataBar[] bars = [];
IQueueData[]? bids = null, asks = null;
int buyCalls = 0, sellCalls = 0;
((TestProxy)(object)sec).Read = (m, args) =>
{
    if (m.Name == "get_Bars") return bars;
    Check((int)args[0]! == bars.Length - 1, "Last input bar");
    if (m.Name == "GetBuyQueue") { ++buyCalls; return bids; }
    if (m.Name == "GetSellQueue") { ++sellCalls; return asks; }
    throw new NotSupportedException(m.Name);
};
void Expect(double expected, double[]? buy, double[]? sell)
{
    bids = buy?.Select((v, i) => Level(100 - i, v)).ToArray();
    asks = sell?.Select((v, i) => Level(101 + i, v)).ToArray();
    buyCalls = sellCalls = 0;
    var series = block.Execute(sec);
    Check(series.Count == bars.Length && series.All(v => v == expected), $"Expected {expected:R}");
    Check(buyCalls == sellCalls && buyCalls == (bars.Length == 0 ? 0 : 1), "Read each side once");
}
Expect(0, null, null);
bars = new IDataBar[5];
Expect(0, null, null);
Expect(0, [], []);
Expect(-30, [10, 20], null);
Expect(33, null, [11, 22]);
Expect(-5, [10, 20], [25]);
var previous = block.Execute(sec);
Expect(13, [9, 8], [10, 20]);
Check(previous.All(v => v == -5), "Preserve the previous result");
Expect(0, [0.1, 0.2], [0.3]);
Expect(0, [0.3], [0.1, 0.2]);
Expect(-7e-17, [0.3], [Math.BitDecrement(0.3)]);
Expect(4e-17, [0.3], [Math.BitIncrement(0.3)]);
Expect(1e-8, [2.4e-7], [2.5e-7]);
Expect(double.Epsilon, [double.MaxValue], [double.Epsilon, double.MaxValue]);
Expect(5, [0, -2, double.NaN, double.PositiveInfinity], [5]);
Expect(-1, Enumerable.Repeat(1d, 1001).ToArray(), [1000]);
var rng = new Random(360);
for (int i = 0; i < 2048; ++i)
{
    bars = new IDataBar[rng.Next(1, 125)];
    int[] Side() => Enumerable.Range(0, rng.Next(65)).Select(_ => rng.Next(100000)).ToArray();
    var buy = Side();
    var sell = Side();
    Expect((sell.Sum() - buy.Sum()) / 1000d,
        buy.Select(v => v / 1000d).ToArray(), sell.Select(v => v / 1000d).ToArray());
}
Console.WriteLine($"QDelta.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
