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

static double[] Reference(double[] x, int period)
{
    // Use direct triangular weights once the full window exists. During
    // warm-up, recompute each constituent mean from decimal prefix sums.
    var result = new double[x.Length];
    var prefix = new decimal[x.Length + 1];
    int n = Math.Clamp(period, 1, Math.Max(1, x.Length));
    int start = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (!double.IsFinite(x[i]))
        {
            start = i + 1;
            result[i] = double.NaN;
            continue;
        }
        prefix[i + 1] = prefix[i] + (decimal)x[i];
        decimal total = 0;
        if (i - start >= 2 * n - 2)
        {
            for (int k = 0; k < 2 * n - 1; k++)
                total += (n - Math.Abs(n - 1 - k)) * (decimal)x[i - k];
            result[i] = (double)(total / n / n);
        }
        else
        {
            int from = Math.Max(start, i - n + 1);
            for (int j = from; j <= i; j++)
            {
                int left = Math.Max(start, j - n + 1);
                total += (prefix[j + 1] - prefix[left]) / (j + 1 - left);
            }
            result[i] = (double)(total / (i + 1 - from));
        }
    }
    return result;
}

var block = new TriangularMA();
Check(block.Period == 20, "default");
Equal(block.Execute([]), [], "empty");
Equal(block.Execute([5]), [5], "one");
Equal(block.Execute([4, 8, 12]), [4, 5, 6], "incomplete window");
block.Period = 2;
Equal(block.Execute([4, 8, 12, 16]), [4, 5, 8, 12], "two");
block.Period = 3;
Equal(block.Execute([0, 0, 0, 0, 9, 0, 0, 0, 0, 0]),
    [0, 0, 0, 0, 1, 2, 3, 2, 1, 0], "five-bar triangle");
Equal(block.Execute([1, 2, 3, double.NaN, 4, 8, 12, double.PositiveInfinity, 7]),
    [1, 1.25, 1.5, double.NaN, 4, 5, 6, double.NaN, 7], "restart");

int[] periods = [.. Enumerable.Range(1, 100), 150, 200, 500, 5000];
if (args.Length == 2)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = data.RootElement.GetProperty("Src").EnumerateArray()
        .Select(p => p.GetProperty("close").GetDouble()).ToArray();
    Check(close.Length > 0, "archive");
    var rows = new List<object>();
    foreach (int p in periods)
    {
        block.Period = p;
        var y = block.Execute(close);
        Equal(y, Reference(close, p), $"archive {p}", 1e-9);
        rows.Add(new { p, y });
    }
    File.WriteAllText(args[1], JsonSerializer.Serialize(rows));
    Console.WriteLine($"BTCUSDT {periods.Length} periods x {close.Length}, {checks} checks, max {maxError:R}");
    return;
}

var rng = new Random(107);
double[] prices = Enumerable.Range(0, 610).Select(i => rng.Next(-500000, 500001) / 100.0).ToArray();
double[] gaps = (double[])prices.Clone();
gaps[0] = gaps[29] = gaps[30] = gaps[277] = double.NaN;
gaps[97] = double.NegativeInfinity;
gaps[600] = double.PositiveInfinity;
foreach (int p in periods.Append(0).Append(-1).Append(int.MaxValue))
{
    block.Period = p;
    Equal(block.Execute(prices), Reference(prices, p), $"prices {p}", 1e-10);
    Equal(block.Execute(gaps), Reference(gaps, p), $"gaps {p}", 1e-10);
    double[] flat = Enumerable.Repeat(50312.5, 310).ToArray();
    Equal(block.Execute(flat), flat, $"flat {p}");
}
block.Period = 20;
var all = block.Execute(gaps);
for (int n = 0; n <= gaps.Length; n++)
    Equal(block.Execute(gaps[..n]), all.Take(n).ToArray(), $"prefix {n}");
double[] drift = Enumerable.Range(0, 100000).Select(i => 1000000.0 + (i % 20) / 4.0).ToArray();
var stable = block.Execute(drift);
Check(stable.Skip(38).All(d => d == 1000002.375), "no drift on a periodic input");
Check(block.Execute(Enumerable.Range(1, 151).Select(i => (double)i).ToArray())[^1] == 132,
    "a linear ramp lags by n - 1");
Equal(block.Execute(prices), Reference(prices, 20), "reuse", 1e-10);
Console.WriteLine($"TriangularMA {checks} checks, max {maxError:R}");
