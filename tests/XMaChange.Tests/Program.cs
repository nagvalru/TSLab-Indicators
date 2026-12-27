using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
var filter = new XMaChange();
if (filter.FilterSize != 5 || filter.Execute(null!).Count != 0)
    throw new Exception("Defaults or null input");

void Check(double[] x, double[] expected, int n = 5)
{
    var copy = x.ToArray();
    filter.FilterSize = n;
    var y = filter.Execute(x);
    if (y.Count != x.Length || y.Count != expected.Length || !x.SequenceEqual(copy))
        throw new Exception("Length or input mutation");
    for (int i = 0; i < x.Length; ++i)
    {
        if (!y[i].Equals(expected[i]))
            throw new Exception($"FilterSize={n} bar {i} expected {expected[i]} got {y[i]}");
        ++checks;
    }
}

const double gap = double.NaN;
Check([], []);
Check([0], [0]);
Check([0, 0, 0, 0], [0, 0, 0, 0]);
Check([1, 5, 9, 13, 17], [1, 1, 1, 1, 1]);
Check([1.5, 6.5, 1.5, -4.5, -4.5], [1.5, 6.5, 1.5, -4.5, -4.5]);
Check([10, 14, 18, 13, 12, 17], [10, 10, 10, 5, 5, 17]);
Check([10, 6, 2, 7, 8, 3], [10, 10, 10, 15, 15, 3]);
Check([10, 12, 15, 10], [10, 10, 10, 10]);
Check([10, 7, 5, 10], [10, 10, 10, 10]);
Check([gap, 1, 3, gap, 14, gap, gap, 19, 14], [gap, 1, 1, gap, 14, gap, gap, 19, 14]);
Check([1, double.PositiveInfinity, 0, double.NegativeInfinity, -9], [1, gap, 0, gap, -9]);
Check([1, 1.5, 2.5], [1, 1, 2.5], 0);
Check([0, Math.BitDecrement(5.0)], [0, 0]);
Check([0, Math.BitIncrement(5.0)], [0, Math.BitIncrement(5.0)]);
Check([double.MinValue, double.MaxValue], [double.MinValue, double.MaxValue], 50);

// With exact quarter units, the first differences can be evaluated as integers.
static double[] IntegerReference(double[] x, int n)
{
    var expected = new double[x.Length];
    int? previous = null;
    int last = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            previous = null;
            expected[i] = double.NaN;
            continue;
        }
        int p = (int)(4 * x[i]);
        int direction = Math.Sign(p - (previous ?? p));
        if (previous is null)
            last = p;
        else if (Math.Abs(p - previous.Value) >= 4 * n)
            last = (p - last) * direction < 0 ? last + 4 * n * direction : p;
        previous = p;
        expected[i] = last / 4.0;
    }
    return expected;
}

var random = new Random(116);
var prices = new double[4096];
int tick = 0;
for (int i = 0; i < prices.Length; i++)
{
    tick += random.Next(-212, 213);
    prices[i] = i % 139 == 0 ? gap : tick / 4.0;
}
for (int n = 1; n <= 50; ++n)
{
    var expected = IntegerReference(prices, n);
    Check(prices, expected, n);
    foreach (int k in new[] { 1, 2, 7, 138, 139, 140, 141, 4095 })
        Check(prices[..k], expected[..k], n);
    Check(prices.Select(v => -v).ToArray(), expected.Select(v => -v).ToArray(), n);
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = file.RootElement.GetProperty("Src").EnumerateArray().Select(v => v.GetProperty("close").GetDouble()).ToArray();
    for (int n = 1; n <= 50; n++)
    {
        var source = new double[close.Length];
        double level = source[0] = close[0];
        for (int i = 1; i < close.Length; i++)
        {
            double delta = close[i] - close[i - 1];
            if (Math.Abs(delta) >= n)
                level = Math.Sign(delta) * (close[i] - level) < 0 ? level + n * Math.Sign(delta) : close[i];
            source[i] = level;
        }
        Check(close, source, n);
    }
}
Console.WriteLine($"XMaChange: {checks} values checked.");
