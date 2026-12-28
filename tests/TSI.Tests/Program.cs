using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var model = new TSI();
if ((model.IntervalCount, model.IntervalSize) != (10, 6)) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IList<double> Run(double[] highs, int count = 10, int size = 6)
{
    feed.High = highs;
    (model.IntervalCount, model.IntervalSize) = (count, size);
    var result = model.Execute(security);
    if (result.Count != highs.Length) throw new Exception("Length");
    ++checks;
    return result;
}
void Check(double value, double expected, double tolerance = 0)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > tolerance))
        throw new Exception($"Got {value:R}, expected {expected:R}");
    ++checks;
}
void Same(IList<double> x, IList<double> y, double tolerance = 0)
{
    Check(x.Count, y.Count);
    for (int i = 0; i < x.Count; ++i) Check(x[i], y[i], tolerance);
}

// Scan the history from right to left, without using rolling maxima.
void Verify(double[] input)
{
    var values = Array.ConvertAll(input, x => (decimal)x);
    for (int size = 2; size <= 20; ++size)
    for (int count = 2; count <= 20; ++count)
    {
        var actual = Run(input, count, size);
        for (int i = 0; i < input.Length; ++i)
        {
            decimal total = 0;
            int groups = 0;
            for (int end = i; end >= 0 && groups < count; end -= size)
            {
                decimal max = values[end];
                for (int j = end - 1; j >= 0 && j > end - size; --j)
                    if (values[j] > max) max = values[j];
                total += max;
                ++groups;
            }
            Check(actual[i], (double)(total / groups), 1e-8);
        }
    }
}

Same(Run([]), Array.Empty<double>());
Same(Run([5]), new double[] { 5 });
Same(Run([1, 4, 3, 8, 2, 1], 2, 2), new double[] { 1, 4, 2.5, 6, 6, 5 });
Same(Run([-5,-4,-3,-5,-9,-8,-7,-6,-2], 2, 2), new double[] { -5,-4,-4,-3.5,-4,-5.5,-6,-7,-4.5 });
var spike = new double[200];
spike[70] = 100;
Same(Run(spike), Enumerable.Range(0, 200).Select(i => i >= 70 && i < 130 ? 10d : 0d).ToArray());
foreach (double flat in new[] { 0, 50.3, -50.3, double.MaxValue, double.MinValue, double.Epsilon })
{
    double[] data = Enumerable.Repeat(flat, 431).ToArray();
    Same(Run(data), data);
    Same(Run(data, 20, 20), data);
}
foreach (double missing in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var data = Enumerable.Repeat(50.3, 520).ToArray();
    data[29] = missing;
    foreach (var (count, size) in new[] { (10, 6), (2, 2), (20, 20), (7, 3) })
    {
        var actual = Run(data, count, size);
        for (int i = 0; i < actual.Count; i++)
            Check(actual[i], i >= 29 && i < 29 + count * size ? double.NaN : 50.3);
    }
}
double big = double.MaxValue;
Check(Run([big, big, -big, -big], 2, 2)[3], 0);
Check(Run([1e308,1e308,1e308,1e308,-1e308,-1e308,-1e308,-1e308], 4, 2)[7], 0);
Check(Run([big,big,big,big,0,0,0,0], 4, 2)[7], big / 2);
Check(Run([big,big,3,3,-big,-big], 3, 2)[5], 1);
Check(Run([0,0,double.Epsilon,double.Epsilon], 2, 2)[3], 0);
Check(Run([0,0,3*double.Epsilon,3*double.Epsilon], 2, 2)[3], 2*double.Epsilon);
var rng = new Random(198);
var mixed = Enumerable.Range(0, 511).Select(i => rng.Next(-3000, 3001) / 8d).ToArray();
Verify(mixed);
var full = Run(mixed);
for (int n = 1; n <= mixed.Length; ++n)
    Same(Run(mixed[..n]), full.Take(n).ToArray());
Same(Run(mixed[200..]).Skip(59).ToArray(), full.Skip(259).ToArray());
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(p => p.GetProperty("high").GetDouble()).ToArray());
}
Console.WriteLine($"TSI: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public double[] High = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_HighPrices" ? High : throw new NotSupportedException(m?.Name);
}
