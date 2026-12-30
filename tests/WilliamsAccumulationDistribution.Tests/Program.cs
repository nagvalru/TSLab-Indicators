using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

int checkedBars = 0;
static ISecurity Feed(Bar[] rows)
{
    var instrument = DispatchProxy.Create<ISecurity, Prices>();
    var proxy = (Prices)instrument;
    proxy.H = rows.Select(b => b.H).ToArray();
    proxy.L = rows.Select(b => b.L).ToArray();
    proxy.C = rows.Select(b => b.C).ToArray();
    return instrument;
}

// An independent signed-distance calculation with decimal prefix sums.
// The inputs in this fixture are exact multiples of 1/8.
static double[] Raw(Bar[] bars)
{
    var expected = new double[bars.Length];
    decimal level = 0;
    for (int i = 0; i < bars.Length; i++)
    {
        if (!bars[i].Valid)
        {
            level = 0;
            expected[i] = double.NaN;
            continue;
        }
        if (i > 0 && bars[i - 1].Valid)
        {
            decimal c = (decimal)bars[i].C;
            decimal change = c - (decimal)bars[i - 1].C;
            level += change > 0 ? Math.Max(change, c - (decimal)bars[i].L)
                : change < 0 ? Math.Min(change, c - (decimal)bars[i].H) : 0;
        }
        expected[i] = (double)level;
    }
    return expected;
}

var block = new WilliamsAccumulationDistribution();
if (block.Smooth != 0) throw new Exception("Default smoothing");
foreach (int invalid in new[] { -1, 21 })
{
    block.Smooth = invalid;
    try { block.Execute(Feed([])); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid length");
}
var bars = Enumerable.Range(0, 620).Select(i =>
{
    double c = (i * 13 % 47 - 18) / 8.0;
    return new Bar(c + (i % 5) / 8.0, c - (i % 7) / 8.0, c);
}).ToArray();
bars[107] = new Bar(double.NaN, 0, 1);
bars[108] = new Bar(3, 0, double.PositiveInfinity);
bars[215] = new Bar(3, 1, 4);
bars[216] = new Bar(1, 3, 2);
bars[312] = new Bar(4, double.NegativeInfinity, 2);
int cases = 0;
for (int length = 0; length <= 20; length++)
{
    block.Smooth = length;
    var filter = new JMA { Length = length, Phase = 100 };
    foreach (int n in new[] { 0, 1, 2, 6, 19, 20, 59, 60, 61, 80, 81, 108, 217, 313, bars.Length })
    {
        var input = bars[..n];
        var actual = block.Execute(Feed(input));
        var raw = Raw(input);
        IList<double> expected = length == 0 ? raw : filter.Execute(raw);
        if (!actual.SequenceEqual(expected)) throw new Exception($"WAD {length} / {n}");
        if (!actual.Take(length + 60).SequenceEqual(raw.Take(length + 60)))
            throw new Exception("Warm-up");
        if (n == bars.Length)
        {
            if (!block.Execute(Feed(input[313..])).SequenceEqual(actual.Skip(313))) throw new Exception("Restart");
            if (!block.Execute(Feed(input[..418])).SequenceEqual(actual.Take(418))) throw new Exception("Prefix");
        }
        var flat = block.Execute(Feed(Enumerable.Repeat(new Bar(5, 1, 2), n).ToArray()));
        if (flat.Count != n || flat.Any(x => x != 0)) throw new Exception("Flat close");
        checkedBars += n;
        cases++;
    }
    double upper = Math.BitIncrement(1.0), lower = Math.BitDecrement(1.0);
    foreach (double next in new[] { lower, 1, upper })
    {
        var two = block.Execute(Feed([new(1, 1, 1), new(upper, lower, next)]));
        double expected = next == 1 ? 0 : next > 1 ? upper - lower : lower - upper;
        if (two[1] != expected) throw new Exception("Adjacent closes");
    }
    var gap = block.Execute(Feed([new(10, 10, 10), new(19, 14, 17), new(9, 6, 8), new(14, 2, 8)]));
    if (!gap.SequenceEqual(new double[] { 0, 7, -2, -2 })) throw new Exception("Gap and tie");
}
block.Smooth = 0;
var cancel = block.Execute(Feed([new(-1e16, -1e16, -1e16), new(0, 0, 0), new(1, 1, 1), new(1e16, 0, 0)]));
if (cancel[3] != 1) throw new Exception("Cancellation");
var tie = Enumerable.Range(0, 200).Select(i => new Bar(103, 99, i >= 150 ? 101 : 100 + i % 3)).ToArray();
var unsmoothed = block.Execute(Feed(tie));
if (!unsmoothed.SequenceEqual(Raw(tie))) throw new Exception("Zero must bypass the filter");
Console.WriteLine($"Passed {cases} combinations, {checkedBars} WAD readings plus flat, tie, ULP, restart and gap tests.");

record struct Bar(double H, double L, double C)
{
    public bool Valid => double.IsFinite(H) && double.IsFinite(L) && double.IsFinite(C) && L <= C && C <= H;
}

public class Prices : DispatchProxy
{
    public double[] H = [], L = [], C = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => H,
        "get_LowPrices" => L,
        "get_ClosePrices" => C,
        _ => throw new NotSupportedException(m?.Name)
    };
}
