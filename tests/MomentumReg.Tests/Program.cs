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

// Evaluate the two-lag recurrence independently of the increment form in the handler.
void Verify(double[] input, int period, int lambda)
{
    var block = new MomentumReg { MomPeriod = period, Lambda = lambda };
    var result = block.Execute(input);
    Require(result.Count == input.Length, "length");
    int first = 0;
    double[] avg = new double[input.Length];
    double alpha = 2.0 / (period + 1);
    for (int i = 0; i < input.Length; ++i)
    {
        if (!double.IsFinite(input[i]))
        {
            first = i + 1;
            Equal(result[i], double.NaN, "gap");
            continue;
        }

        avg[i] = i - first < 3 ? input[i] :
            (alpha * input[i] + (1 + 2 * lambda - alpha) * avg[i - 1] - lambda * avg[i - 2]) / (1 + lambda);
        double expected = avg[i] == 0 ? double.NaN :
            i == first ? 0 : (1 - avg[i - 1] / avg[i]) * 100;
        Equal(result[i], expected, $"P{period} L{lambda} bar {i}");
    }
}

var rm = new MomentumReg();
Require(rm.MomPeriod == 10 && rm.Lambda == 5, "defaults");
Require(rm.Execute(Array.Empty<double>()).Count == 0, "empty");
var seed = rm.Execute(new double[] { 60, 80, 100, 111 });
Equal(seed[0], 0, "first");
Equal(seed[1], 25, "current denominator");
Equal(seed[2], 20, "third");
Equal(seed[3], 100.0 * 17 / 117, "fourth");
var gaps = new[] { 100, 0, 100, 111, double.NaN, 0, 10, 5, 6, double.NegativeInfinity, -10, -5, -4, -3 };
Verify(gaps, 10, 5);
Require(double.IsNaN(rm.Execute(gaps)[1]) && rm.Execute(gaps)[2] == 100, "zero and recovery");
Require(double.IsNaN(rm.Execute(gaps)[5]) && rm.Execute(gaps)[10] == 0, "restart");
var random = new Random(168);
var data = Enumerable.Range(0, 347).Select(i => 110 + 9 * Math.Sin(i * 0.1) + random.NextDouble()).ToArray();
for (int p = 2; p <= 20; ++p)
    for (int k = 0; k <= 20; ++k)
    {
        Verify(data, p, k);
        var block = new MomentumReg { MomPeriod = p, Lambda = k };
        Require(block.Execute(Enumerable.Repeat(0.1, 347).ToArray()).All(x => x == 0), "flat");
        var full = block.Execute(data);
        foreach (int end in new[] { 1, 2, 3, 4, 17, 91, 178, 346 })
            Require(full.Take(end).SequenceEqual(block.Execute(data[..end])), "prefix");
    }

if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var prices = doc.RootElement.GetProperty("Closing").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    foreach (int n in new[] { 2, 5, 9, 10, 19, 20 })
    {
        foreach (int k in new[] { 0, 5, 12, 20 })
            Verify(prices, n, k);
        var actual = new MomentumReg { MomPeriod = n, Lambda = 0 }.Execute(prices);
        var stock = doc.RootElement.GetProperty($"Rate{n}").EnumerateArray().ToArray();
        for (int i = 400; i < prices.Length; ++i)
            Equal(actual[i], stock[i].GetDouble(), $"TSLab {n} at {i}");
    }
}
Console.WriteLine($"MomentumReg: {checks:N0} checks passed.");
