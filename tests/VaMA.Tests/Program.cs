using System.Text.Json;
using TSLabIndicators;

int checks = 0;
double maxError = 0;
void Check(bool ok, string detail)
{
    checks++;
    if (!ok) throw new Exception(detail);
}

void Equal(IList<double> actual, IList<double> expected, string detail, double tolerance = 0)
{
    Check(actual.Count == expected.Count, detail + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        checks++;
        if (actual[i].Equals(expected[i])) continue;
        double delta = Math.Abs(actual[i] - expected[i]);
        if (!(delta <= tolerance))
            throw new Exception($"{detail} bar {i + 1}: {actual[i]:R} != {expected[i]:R}");
        maxError = Math.Max(maxError, delta);
    }
}

// Evaluate the three differences literally in decimal, using full arrays
// rather than the handler's ring buffer and centered expression.
static double[] Reference(double[] x, int length, bool smooth)
{
    int p = Math.Clamp(length, 1, 30);
    var first = new decimal[x.Length];
    var result = new double[x.Length];
    decimal last = 0;
    int start = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (!double.IsFinite(x[i]))
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        decimal price = (decimal)x[i];
        first[i] = i == start ? price : (2 * price + (p - 1) * first[i - 1]) / (p + 1);
        decimal value = price;
        if (i - start + 1 >= p)
        {
            decimal m = first[i], u = first[i - p / 4], v = first[i - p / 8], w = first[i - p / 12];
            decimal d1 = m - u;
            decimal d2 = m - 2 * u + v;
            decimal d3 = m - 3 * u + 3 * v - w;
            value = m + d1 + d2 / 2 + d3 / 6;
        }
        int q = Math.Max(1, p / 4);
        last = smooth && i != start ? (2 * value + (q - 1) * last) / (q + 1) : value;
        result[i] = (double)last;
    }
    return result;
}

var block = new VaMA();
Check(block.Length == 14 && !block.DoubleSmooth, "defaults");
var ramp = Enumerable.Range(1, 151).Select(i => (double)i).ToArray();
var pulse = Enumerable.Range(0, 170).Select(i => i == 79 ? 1d : 0d).ToArray();
var prices = Enumerable.Range(0, 231).Select(i => 50000 + Math.Sin(i * 0.6) * 317 + (i >= 60 ? 600 : 0)).ToArray();
prices[0] = prices[47] = prices[48] = double.NaN;
prices[129] = double.PositiveInfinity;
prices[132] = double.NegativeInfinity;
double[] saved = prices.ToArray();
var flat = Enumerable.Repeat(50382.7, 180).ToArray();
var big = Enumerable.Repeat(double.MaxValue, 80).ToArray();
foreach (int p in Enumerable.Range(0, 31).Concat(new[] { int.MinValue, int.MaxValue }))
{
    block.Length = p;
    foreach (bool smooth in new[] { false, true })
    {
        block.DoubleSmooth = smooth;
        Equal(block.Execute([]), [], "empty");
        Equal(block.Execute([5]), [5], "single");
        Equal(block.Execute(flat), flat, "constant");
        Equal(block.Execute(big), big, "large constant");
        Equal(block.Execute(pulse), Reference(pulse, p, smooth), "pulse", 1e-12);
        var y = block.Execute(ramp);
        Equal(y, Reference(ramp, p, smooth), "ramp", 1e-11);
        if (p <= 7 && smooth)
            Equal(y, new VaMA { Length = p }.Execute(ramp), "no zero period in second EMA");
        if (p <= 1 || p == 6)
        {
            Equal(y, ramp, "identity");
            double[] raw = [0.125, -0.003, 5e20, 1, 0.33, -0.25, 0.5, 0];
            Equal(block.Execute(raw), raw, "identity after large jump");
        }
        var full = block.Execute(prices);
        Equal(full, Reference(prices, p, smooth), "gaps", 1e-8);
        Equal(full.Skip(133).ToArray(), block.Execute(prices[133..]), "restart");
        for (int n = 0; n <= prices.Length; n++)
            Equal(block.Execute(prices[..n]), full.Take(n).ToArray(), "prefix");
        Equal(prices, saved, "input unchanged");
    }
}
var shortEma = new VaMA { Length = 2, DoubleSmooth = true };
Equal(shortEma.Execute([0, 3, 0, 0]), [0, 2, 2.0 / 3, 2.0 / 9], "alternating tail", 1e-14);
Check(double.IsFinite(shortEma.Execute([-double.MaxValue, double.MaxValue])[1]), "opposite extremes");
var firstWindow = new VaMA { Length = 4 };
Equal(firstWindow.Execute([0, 0, 0, 5]), [0, 0, 0, 7], "first correction", 1e-14);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var x = file.RootElement.GetProperty("Src").EnumerateArray().Select(q => q.GetProperty("close").GetDouble()).ToArray();
    var rows = new List<object>();
    for (int p = 0; p <= 30; p++)
    {
        foreach (bool smooth in new[] { false, true })
        {
            block.Length = p;
            block.DoubleSmooth = smooth;
            var y = block.Execute(x);
            Equal(y, Reference(x, p, smooth), $"BTC {p}/{smooth}", 1e-8);
            rows.Add(new { p, smooth, y });
        }
    }
    if (args.Length > 1) File.WriteAllText(args[1], JsonSerializer.Serialize(rows));
}
Console.WriteLine($"VaMA: {checks} checks passed, max error {maxError:R}.");
