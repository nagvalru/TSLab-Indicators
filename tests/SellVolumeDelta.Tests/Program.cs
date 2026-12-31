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
static ITrade Trade(TradeDirection side, double quantity)
{
    var t = DispatchProxy.Create<ITrade, TestProxy>();
    ((TestProxy)(object)t).Read = (m, _) => m.Name switch
    {
        "get_Direction" => side,
        "get_Quantity" => quantity,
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
static ITrade Buy(double q) => Trade(TradeDirection.Buy, q);
static ITrade Sell(double q) => Trade(TradeDirection.Sell, q);
static ITrade Other(double q) => Trade(TradeDirection.Unknown, q);
var block = new SellVolumeDelta();
try { block.Execute(null!); throw new Exception("null source"); }
catch (ArgumentNullException) { ++checks; }
Check(block.Execute(Source()).Count == 0, "Empty series");
ITrade[][] rows =
[
    [Buy(40), Sell(50), Buy(60)], [Sell(100), Buy(50)], [Buy(8), Sell(8), Other(90)],
    [Sell(20)], [Buy(40)], [], [Other(80)], [Buy(.125), Sell(.25)],
    [Buy(.1), Buy(.2), Sell(.3)], [Buy(77), Sell(56)], [Sell(0), Buy(1)],
    [Sell(3), Buy(double.NaN), Other(1), Buy(-1), Sell(double.PositiveInfinity)],
    [Buy(2), Sell(4), Sell(4)], [Sell(.1), Sell(.2), Buy(.3)]
];
double[] expected = [.5, 2, 1, double.NaN, 0, double.NaN, double.NaN, 2, 1, 56d / 77d, 0, double.NaN, 4, 1];
for (int length = 1; length <= rows.Length; length++)
{
    var values = block.Execute(Source(rows[..length]));
    Check(values.Count == length, "Lengths");
    for (int i = 0; i < length; i++) Check(values[i].Equals(expected[i]), $"Bar {i}");
}
foreach (double q in new[] { .1, .3, 1d, 10d, 100000d })
foreach (double x in new[] { Math.BitDecrement(q), q, Math.BitIncrement(q) })
{
    var v = block.Execute(Source([Buy(x), Sell(q)], [Sell(x), Buy(q)]));
    Check(v[0].CompareTo(1d) == q.CompareTo(x), $"Buy boundary {q:R} / {x:R}");
    Check(v[1].CompareTo(1d) == x.CompareTo(q), $"Sell boundary {x:R} / {q:R}");
}
var equal = Enumerable.Repeat(Buy(.001), 1000).Append(Sell(1)).ToArray();
Check(block.Execute(Source(equal))[0] == 1, "Decimal sum");
var random = new Random(355);
var tape = new List<ITrade[]>();
var truth = new List<double>();
for (int i = 0; i < 2048; i++)
{
    long buy = 0, sell = 0;
    var bar = new List<ITrade>();
    int size = random.Next(0, 40);
    for (int j = 0; j < size; j++)
    {
        int n = random.Next(1, 5000);
        int side = random.Next(3);
        double quantity = n / 1000d;
        if (side == 0) { bar.Add(Buy(quantity)); buy += n; }
        else if (side == 1) { bar.Add(Sell(quantity)); sell += n; }
        else bar.Add(Other(quantity));
    }
    truth.Add(buy == 0 ? double.NaN : (double)sell / buy);
    tape.Add(bar.ToArray());
}
var all = block.Execute(Source(tape.ToArray()));
var inverse = new BuyVolumeDelta().Execute(Source(tape.ToArray()));
var reversed = block.Execute(Source(tape.Select(bar => bar.Reverse().ToArray()).ToArray()));
for (int i = 0; i < truth.Count; i++)
{
    Check(double.IsNaN(truth[i]) ? double.IsNaN(all[i]) :
        Math.Abs(all[i] - truth[i]) <= 5e-16 * truth[i], $"Integer units {i}");
    if (all[i] > 0) Check(Math.Abs(all[i] * inverse[i] - 1) <= 3e-16, $"Reciprocal {i}");
    if (all[i] == 0) Check(double.IsNaN(inverse[i]), $"No sells {i}");
    if (inverse[i] == 0) Check(double.IsNaN(all[i]), $"No buys {i}");
    Check(reversed[i].Equals(all[i]), $"Order {i}");
}
Console.WriteLine($"SellVolumeDelta.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
