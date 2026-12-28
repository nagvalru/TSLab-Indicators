using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
var obv = new OBV();
IList<double> Run(double[] prices, double[] volumes)
{
    var instrument = DispatchProxy.Create<ISecurity, Feed>();
    var feed = (Feed)(object)instrument;
    feed.Closes = prices;
    feed.Volumes = volumes;
    return obv.Execute(instrument);
}
void Check(IList<double> values, IList<double> expected, string id)
{
    if (values.Count != expected.Count) throw new Exception(id + " length");
    ++checks;
    for (int i = 0; i < values.Count; i++)
    {
        double a = values[i], b = expected[i];
        if (!a.Equals(b) && (!double.IsFinite(b) || !(Math.Abs(a - b) <= 1e-8)))
            throw new Exception($"{id} bar {i}: expected {b:R}, got {a:R}");
        ++checks;
    }
}
void Verify(double[] prices, double[] volumes, bool allPrefixes)
{
    // Use independent decimal totals for up and down bars.
    decimal positive = 0, negative = 0;
    var reference = new double[prices.Length];
    for (int i = 0; i < prices.Length; i++)
    {
        if (i == 0 || prices[i] > prices[i - 1]) positive += (decimal)volumes[i];
        if (i > 0 && prices[i] < prices[i - 1]) negative += (decimal)volumes[i];
        reference[i] = (double)(positive - negative);
    }
    var full = Run(prices, volumes);
    Check(full, reference, "decimal");
    var lengths = allPrefixes ? Enumerable.Range(0, prices.Length)
        : new[] { 0, 1, 2, 5, 10, 100, prices.Length - 1 };
    foreach (int end in lengths)
    {
        var prefix = Run(prices[..end], volumes[..end]);
        if (!prefix.SequenceEqual(full.Take(end))) throw new Exception($"history {end}");
        checks += end + 1;
    }
}

Check(Run([], []), Array.Empty<double>(), "empty");
Check(Run([10], [4.25]), new[] { 4.25 }, "first");
Check(Run([10,11,10,10,12,13], [5,3,4,8,0,1.5]), new double[] {5,8,4,4,4,5.5}, "steps");
Check(Run([4,3,2,2,4], [0,5,4,9,10]), new double[] {0,-5,-9,-9,1}, "below zero");
Check(Run([10,12,9,10], [1e16,1,1e16,1]), new double[] {1e16,1e16,1,2}, "cancellation");
Check(Run([1,0,1,2], [1,1e16,1e16,1]), new double[] {1,-1e16,1,2}, "larger term");
Check(Run([-2,-2,-1,-3], [0.1,100,0.2,0.3]), new double[] {0.1,0.1,0.3,0}, "negative prices");
Check(Run([1,Math.BitIncrement(1),1], [1,2,3]), new double[] {1,3,0}, "small price move");
foreach (double gap in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    Check(Run([10,11,gap,10,11], [7,2,3,4,5]), new[] {7,9,double.NaN,4,9}, "close gap");
    Check(Run([10,11,10,11], [7,gap,4,5]), new[] {7,double.NaN,4,9}, "volume gap");
    Check(Run([gap,10,12,gap,gap], [2,3,2,3,5]), new[] {double.NaN,3,5,double.NaN,double.NaN}, "ends");
    Check(Run([3,5,5,8,7], [1e16,1,gap,5,4]), new[] {1e16,1e16,double.NaN,5,1}, "reset correction");
}
var random = new Random(170);
var qty = Enumerable.Range(0, 100000).Select(_ => random.Next(100000) / 1000d).ToArray();
Verify(Enumerable.Repeat(0.1, 100000).ToArray(), qty, false);
Verify(Enumerable.Range(0, 100000).Select(_ => random.Next(-10,11) / 10d).ToArray(), qty, false);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = file.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    Verify(bars.Select(b => b.GetProperty("close").GetDouble()).ToArray(),
           bars.Select(b => b.GetProperty("volume").GetDouble()).ToArray(), true);
}
Console.WriteLine($"OBV: {checks:N0} checks passed.");

public class Feed : DispatchProxy
{
    public double[] Closes = [];
    public double[] Volumes = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name switch
        {
            "get_ClosePrices" => Closes,
            "get_Volumes" => Volumes,
            _ => throw new NotSupportedException(method?.Name)
        };
}
