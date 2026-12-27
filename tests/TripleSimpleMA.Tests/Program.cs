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

static double[] Reference(double[] x, int n)
{
    // Calculate each SMA directly in decimal, with no rolling totals.
    static decimal[] Mean(decimal[] values, int n)
    {
        var result = new decimal[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            int from = Math.Max(0, i - n + 1);
            decimal sum = 0;
            for (int j = from; j <= i; j++) sum += values[j];
            result[i] = sum / (i - from + 1);
        }
        return result;
    }

    var y = new double[x.Length];
    int i = 0;
    while (i < x.Length)
    {
        if (!double.IsFinite(x[i]))
        {
            y[i++] = double.NaN;
            continue;
        }
        int start = i;
        while (i < x.Length && double.IsFinite(x[i])) i++;
        var a = Mean(Array.ConvertAll(x[start..i], v => (decimal)v), n);
        var b = Mean(a, n);
        var c = Mean(b, n);
        for (int j = 0; j < a.Length; j++)
            y[start + j] = (double)(3 * a[j] - 3 * b[j] + c[j]);
    }
    return y;
}

var block = new TripleSimpleMA();
Check(block.TsmaPeriod == 14, "default");
Equal(block.Execute([]), [], "empty");
Equal(block.Execute([5]), [5], "one");
Equal(block.Execute([1, 2, 3, 4]), [1, 1.875, 2.75, 3.625], "partial windows");
Equal(block.Execute([1, 2, double.NaN, 10, 11, 12]), [1, 1.875, double.NaN, 10, 10.875, 11.75], "reset all three stages after a gap");
block.TsmaPeriod = 1;
Equal(block.Execute([1, -32, 0.1, 2, double.MaxValue]), [1, -32, 0.1, 2, double.MaxValue], "identity");
block.TsmaPeriod = 2;
Equal(block.Execute([0, 0, 0, 8, 0, 0, 0, 0]), [0, 0, 0, 7, 3, -3, 1, 0], "impulse response");
Equal(block.Execute([0, 0, 0, 8, 8, 8, 8, 8]), [0, 0, 0, 7, 10, 7, 8, 8], "overshoot after a step");

void Test(double[] values, int n, IList<double> result, string title)
{
    Equal(result, Reference(values, n), title + " " + n, 1e-9);
}

if (args.Length == 2)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = data.RootElement.GetProperty("Src").EnumerateArray()
        .Select(p => p.GetProperty("close").GetDouble()).ToArray();
    Check(close.Length > 0, "archive");
    var rows = new List<object>();
    for (int p = 1; p <= 50; p++)
    {
        block.TsmaPeriod = p;
        var y = block.Execute(close);
        Test(close, p, y, "BTCUSDT");
        rows.Add(new { p, y });
    }
    File.WriteAllText(args[1], JsonSerializer.Serialize(rows));
    Console.WriteLine($"BTCUSDT 50 periods x {close.Length}, {checks} checks, max {maxError:R}");
    return;
}

var rng = new Random(109);
double[] prices = Enumerable.Range(0, 610).Select(i => rng.Next(-500000, 500001) / 100.0).ToArray();
double[] gaps = (double[])prices.Clone();
gaps[0] = gaps[29] = gaps[30] = gaps[277] = double.NaN;
gaps[97] = double.NegativeInfinity;
gaps[600] = double.PositiveInfinity;
var ramp = Enumerable.Range(1, 200).Select(i => (double)i).ToArray();
var parabola = ramp.Select(i => i * i).ToArray();
foreach (int p in Enumerable.Range(1, 50).Append(int.MinValue).Append(int.MaxValue))
{
    block.TsmaPeriod = p;
    int n = Math.Clamp(p, 1, 50);
    Test(prices, n, block.Execute(prices), "prices");
    Test(gaps, n, block.Execute(gaps), "gaps");
    var flat = Enumerable.Repeat(50312.5, 500).ToArray();
    Equal(block.Execute(flat), flat, "flat");
    // Three successive differences cancel linear and quadratic lag.
    int firstFull = 3 * (n - 1);
    foreach (var trend in new[] { ramp, parabola })
        Equal(block.Execute(trend).Skip(firstFull).ToArray(), trend[firstFull..], "full windows", 1e-9);
}
block.TsmaPeriod = 14;
var all = block.Execute(gaps);
for (int n = 0; n <= gaps.Length; n++)
    Equal(block.Execute(gaps[..n]), all.Take(n).ToArray(), $"prefix {n}");
Test(prices, 14, block.Execute(prices), "reuse");
Console.WriteLine($"TripleSimpleMA {checks} checks, max {maxError:R}");
