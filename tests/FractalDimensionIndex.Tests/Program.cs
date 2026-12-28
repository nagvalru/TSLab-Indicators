using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new InvalidOperationException(description);
    ++checks;
}
void Near(double value, double expected, string description)
{
    Check(double.IsNaN(expected) ? double.IsNaN(value) : Math.Abs(value - expected) < 1e-13,
          $"{description}: {value:R} vs {expected:R}");
}

var block = new FractalDimensionIndex();
Check(block.Length == 60 && block.Smooth == 5 && !block.LinearWeigthed, "defaults");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
Check(block.Execute(new double[59]).All(double.IsNaN), "short");
var flat = Enumerable.Repeat(50384.55, 180).ToArray();
double horizontal = 1 + Math.Log(118.0 / 60) / Math.Log(120);
var zigzag = flat.Select((v, i) => v + i % 2).ToArray();
var ramp = flat.Select((_, i) => (double)i).ToArray();
foreach (bool weights in new[] { false, true })
{
    block.LinearWeigthed = weights;
    var constant = block.Execute(flat);
    var alternating = block.Execute(zigzag);
    var up = block.Execute(ramp);
    var down = block.Execute(ramp.Reverse().ToList());
    for (int i = 59; i < flat.Length; ++i)
    {
        Near(constant[i], horizontal, "flat");
        Near(alternating[i], 1.9965183754647358, "alternating");
        Near(up[i], 1.2154338604800152, "straight");
        Near(up[i], down[i], "direction");
    }
}
foreach (var gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var broken = (double[])zigzag.Clone();
    broken[99] = gap;
    Array.Fill(broken, 2.0, 100, 80);
    var result = block.Execute(broken);
    Check(result.Skip(99).Take(60).All(double.IsNaN), "gap");
    Near(result[159], horizontal, "fresh average after a gap");
}

block.Length = 2;
block.Smooth = 1;
Near(block.Execute(new[] { 47823d, 47823d })[1], 1, "two equal closes");
foreach (var value in new[] { double.MaxValue, double.Epsilon, 1.0 })
    Near(block.Execute(new[] { -value, value })[1], 1.5804820237218407, "opposite extremes");
foreach (var (n, m) in new[] { (1, 5), (101, 5), (60, 0), (60, 11) })
{
    block.Length = n;
    block.Smooth = m;
    try
    {
        block.Execute(flat);
        throw new InvalidOperationException("Accepted invalid parameters");
    }
    catch (ArgumentOutOfRangeException) { checks++; }
}

// Compute the lengths between normalized coordinates independently.
// Smooth by applying the EMA recurrence with the first full window as seed.
void Compare(double[] src)
{
    for (int n = 2; n <= 100; ++n)
    foreach (bool weighted in new[] { false, true })
    {
        var index = new double[src.Length];
        Array.Fill(index, double.NaN);
        for (int i = n - 1; i < src.Length; ++i)
        {
            var window = src[(i + 1 - n)..(i + 1)];
            if (!window.All(double.IsFinite)) continue;
            double low = window.Min(), high = window.Max();
            double Y(int k) => high == low ? 0 : (window[k] - low) / (high - low);
            double distance = 0;
            for (int k = n - 1; k > 0; --k)
                distance += double.Hypot(1d / n, Y(k) - Y(k - 1)) * (weighted ? 2d * k / n : 1);
            index[i] = 1 + (Math.Log(distance) + Math.Log(2)) / Math.Log(2 * n);
        }
        for (int m = 1; m <= 10; ++m)
        {
            block.Length = n;
            block.Smooth = m;
            block.LinearWeigthed = weighted;
            var actual = block.Execute(src);
            Check(actual.Count == src.Length, "length");
            double expected = double.NaN;
            for (int i = 0; i < src.Length; ++i)
            {
                expected = double.IsNaN(expected) ? index[i] : ((m - 1) * expected + 2 * index[i]) / (m + 1);
                Near(actual[i], expected, $"N={n}, EMA={m}, weighted={weighted}, i={i}");
            }
            if (m == 5)
            {
                int stop = src.Length - 10;
                Check(block.Execute(src[..stop]).SequenceEqual(actual.Take(stop)), "closed bars");
            }
        }
    }
}

double[] sample = Enumerable.Range(0, 360).Select(i => i < 110 ? 2.0 : Math.Sin(i * 0.1) + i % 7).ToArray();
sample[210] = double.NaN;
Compare(sample);
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Compare(data.RootElement.GetProperty("Closing").EnumerateArray().Select(v => v.GetDouble()).ToArray());
}
Console.WriteLine($"PASS: {checks} checks");
