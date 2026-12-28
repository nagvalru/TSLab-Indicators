using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}

void Equal(double actual, double expected, string id)
{
    Require(double.IsNaN(expected) ? double.IsNaN(actual) :
        double.IsFinite(actual) && Math.Abs(actual - expected) <= 1e-10 * Math.Max(1, Math.Abs(expected)),
        $"{id} expected {expected:R}, got {actual:R}");
}

// Recompute each complete mean independently. Use a weighted sum for the EMA update.
void Verify(double[] input, int period, int smooth)
{
    var block = new MomentumAnchored { MomPeriod = period, Smooth = smooth };
    var result = block.Execute(input);
    Require(result.Count == input.Length, "length");
    int first = 0, width = 2 * period + 1;
    double average = 0;
    for (int i = 0; i < input.Length; ++i)
    {
        double x = input[i], expected = double.NaN;
        if (!double.IsFinite(x))
            first = i + 1;
        else
        {
            average = i == first || smooth <= 1 ? x :
                (2 * x + (smooth - 1) * average) / (smooth + 1);
            if (i - first + 1 >= width)
            {
                double sum = 0;
                for (int j = i - width + 1; j <= i; ++j) sum += input[j];
                if (sum != 0) expected = 100 * (average / (sum / width) - 1);
            }
        }
        Equal(result[i], expected, $"{period}/{smooth} at {i}");
    }
}

var am = new MomentumAnchored();
Require(am.MomPeriod == 11 && am.Smooth == 6, "defaults");
Require(am.Execute(Array.Empty<double>()).Count == 0, "empty");
var ramp = Enumerable.Range(100, 100).Select(i => (double)i).ToArray();
foreach (int n in new[] { 1, 2, 8, 11, 16, 22, 23, 24, 25, 40, 41, 42, 100 })
    Verify(ramp[..n], 11, 6);
var plain = new MomentumAnchored { Smooth = 0 }.Execute(ramp);
Require(plain.Take(22).All(double.IsNaN), "no premature signals");
Equal(plain[22], 100.0 * 11 / 111, "first full 23-bar window");
Equal(plain[24], 100.0 * 11 / 113, "23 bars, not 11");
Require(plain.SequenceEqual(new MomentumAnchored { Smooth = 1 }.Execute(ramp)), "no smoothing");
var random = new Random(167);
var data = Enumerable.Range(0, 347).Select(i => 110 + 11 * Math.Sin(i / 13d) + random.NextDouble()).ToArray();
var gaps = (double[])data.Clone();
gaps[25] = double.NaN;
gaps[26] = double.NaN;
gaps[120] = double.PositiveInfinity;
gaps[201] = double.NegativeInfinity;
foreach (int n in new[] { 8, 11, 20 })
foreach (int k in new[] { 0, 1, 6, 20 })
{
    Verify(gaps, n, k);
    Verify(ramp.Reverse().ToArray(), n, k);
    Verify(ramp.Select(x => -x).ToArray(), n, k);
    Verify(new double[96], n, k);
    Verify(Enumerable.Range(0, 140).Select(i => i is >= 42 and < 91 ? 0d : 10d).ToArray(), n, k);
    var block = new MomentumAnchored { MomPeriod = n, Smooth = k };
    var constant = block.Execute(Enumerable.Repeat(0.1, 100).ToArray());
    Require(constant.Skip(n * 2).All(x => x == 0), "constant");
    var full = block.Execute(data);
    foreach (int end in new[] { 1, 17, 22, 23, 24, 41, 91, 178, 346 })
        Require(full.Take(end).SequenceEqual(block.Execute(data[..end])), "prefix");
}
var cancel = Enumerable.Range(-11, 24).Select(x => (double)x).ToArray();
Require(double.IsNaN(am.Execute(cancel)[22]) && double.IsFinite(am.Execute(cancel)[23]), "zero reference");
Require(double.IsNaN(am.Execute(gaps)[48]) && double.IsFinite(am.Execute(gaps)[49]), "restart");
for (int p = 8; p <= 20; ++p)
    for (int k = 0; k <= 20; ++k)
        Verify(data, p, k);

if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = doc.RootElement.GetProperty("Closing").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    foreach (var (n, k) in new[] { (8, 20), (11, 6), (11, 0), (11, 1), (11, 12), (13, 4), (20, 6), (20, 20), (20, 0), (8, 0) })
    {
        Verify(prices, n, k);
        var actual = new MomentumAnchored { MomPeriod = n, Smooth = k }.Execute(prices);
        var stock = doc.RootElement.GetProperty($"Anch{n}S{k}").EnumerateArray().ToArray();
        for (int i = 2 * n; i < prices.Length; ++i)
            Equal(actual[i], stock[i].GetDouble(), $"TSLab {n}/{k} at {i}");
    }
}
Console.WriteLine($"MomentumAnchored: {checks:N0} checks passed.");
