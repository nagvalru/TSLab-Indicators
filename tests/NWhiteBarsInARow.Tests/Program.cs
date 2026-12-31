using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, PriceSeries>();
var data = (PriceSeries)(object)source;
var block = new NWhiteBarsInARow();
int checks = 0;
void Require(bool ok)
{
    if (!ok) throw new InvalidOperationException($"Mismatch at check {checks}, N={block.NBars}, shift={block.backshift}");
    checks++;
}
void Check(double[] open, double[] close)
{
    data.Open = open;
    data.Close = close;
    var result = block.Execute(source);
    Require(result.Count == close.Length);
    // Reversing open and close must give the same result in the bearish block.
    data.Open = close;
    data.Close = open;
    var mirror = new NBlackBarsInARow { NBars = block.NBars, backshift = block.backshift };
    Require(result.SequenceEqual(mirror.Execute(source)));
    data.Open = open;
    data.Close = close;
    for (int i = 0; i < result.Count; ++i)
    {
        int start = i - block.backshift - block.NBars + 1;
        bool expected = start >= 0;
        for (int j = start; expected && j < start + block.NBars; ++j)
            expected = double.IsFinite(open[j]) && double.IsFinite(close[j]) && close[j] > open[j];
        Require(result[i] == expected);
    }
}
Require(block.NBars == 3 && block.backshift == 0);
Check([], []);
Check([5, 3, 1], [6, 4, 2]); // Falling closes can still be above their respective opens.
Require(block.Execute(source).SequenceEqual([false, false, true]));
Check([1, 3, 2], [4, 3, 2]);
var random = new Random(349);
var opens = Enumerable.Range(0, 2048).Select(i => random.NextDouble() * 100).ToArray();
var closes = opens.Select(x => x + random.Next(-1, 9)).ToArray();
for (int n = 3; n <= 10; n++)
for (int offset = 0; offset <= 5; offset++)
{
    block.NBars = n;
    block.backshift = offset;
    int count = n + offset;
    var a = Enumerable.Repeat(10.0, count + 12).ToArray();
    var b = Enumerable.Repeat(11.0, a.Length).ToArray();
    Check(a[..(count - 1)], b[..(count - 1)]);
    Check(a, b);
    Require(block.Execute(source).IndexOf(true) == count - 1);
    Check(b, a);
    Require(!block.Execute(source).Any(x => x));
    Check(a, a);
    foreach (var price in new[] { Math.BitDecrement(10), 10, Math.BitIncrement(10),
                                   double.NaN, double.NegativeInfinity, double.PositiveInfinity })
    {
        var changed = (double[])b.Clone();
        changed[1] = price;
        Check(a, changed);
        var changedOpen = (double[])a.Clone();
        changedOpen[1] = price;
        var other = (double[])b.Clone();
        other[1] = 10;
        Check(changedOpen, other);
    }
    Check(opens, closes);
    var full = block.Execute(source);
    Check(opens[..41], closes[..41]);
    Require(block.Execute(source).SequenceEqual(full.Take(41)));
}
foreach (var (n, shift) in new[] { (2, 0), (11, 0), (3, -1), (3, 6) })
{
    block.NBars = n;
    block.backshift = shift;
    try { block.Execute(source); throw new Exception("Invalid setting accepted"); }
    catch (ArgumentOutOfRangeException ex) { Require(ex.ParamName == (n == 3 ? "backshift" : "NBars")); }
}
Console.WriteLine($"{checks} checks passed.");

public class PriceSeries : DispatchProxy
{
    public double[] Open = [], Close = [];
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_OpenPrices" => Open,
        "get_ClosePrices" => Close,
        _ => throw new NotSupportedException(method?.Name)
    };
}
