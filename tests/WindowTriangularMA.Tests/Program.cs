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
    // Use individual window weights, independent of the rolling sums.
    var result = new double[x.Length];
    int start = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        decimal total = 0;
        if (i - start + 1 >= n)
        {
            int weights = 0;
            for (int j = 0; j < n; ++j)
            {
                int w = Math.Min(j + 1, n - j);
                total += w * (decimal)x[i - j];
                weights += w;
            }
            result[i] = (double)(total / weights);
        }
        else
        {
            // Recover each partial average directly from its inputs.
            int count = Math.Min(i - start + 1, n / 2 + 1);
            for (int j = 0; j < count; ++j)
            {
                int used = Math.Min(i - j - start + 1, (n + 1) / 2);
                decimal sum = 0;
                for (int k = 0; k < used; ++k)
                    sum += (decimal)x[i - j - k];
                total += sum / used;
            }
            result[i] = (double)(total / count);
        }
    }
    return result;
}

var block = new WindowTriangularMA();
Check(block.Period == 14, "default");
Equal(block.Execute([]), [], "empty");
Equal(block.Execute([5]), [5], "one");
Equal(block.Execute([4, 8, 12]), [4, 5, 6], "incomplete window");
var ramp = Enumerable.Range(1, 150).Select(i => (double)i).ToArray();
var rising = block.Execute(ramp);
Check(rising[13] == 7.5 && rising[14] == 8.5, "no false dip on the first full window");
Check(rising.Zip(rising.Skip(1)).All(p => p.First < p.Second), "strictly increasing");
block.Period = 5;
Equal(block.Execute([0, 0, 0, 0, 9, 0, 0, 0, 0, 0]),
    [0, 0, 0, 0, 1, 2, 3, 2, 1, 0], "odd: one central bar");
block.Period = 6;
Equal(block.Execute([0, 0, 0, 0, 0, 12, 0, 0, 0, 0, 0, 0]),
    [0, 0, 0, 0, 0, 1, 2, 3, 3, 2, 1, 0], "even: two central bars");

void Test(double[] values, int n, IList<double> result, string title)
{
    Equal(result, Reference(values, n), title + " " + n, 1e-9);
    if (n % 2 == 1)
        Equal(result, new TriangularMA { Period = (n + 1) / 2 }.Execute(values), "equal stages");
}

if (args.Length == 2)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var close = data.RootElement.GetProperty("Src").EnumerateArray()
        .Select(p => p.GetProperty("close").GetDouble()).ToArray();
    Check(close.Length > 0, "archive");
    var rows = new List<object>();
    for (int p = 5; p <= 30; p++)
    {
        block.Period = p;
        var y = block.Execute(close);
        Test(close, p, y, "BTCUSDT");
        rows.Add(new { p, y });
    }
    File.WriteAllText(args[1], JsonSerializer.Serialize(rows));
    Console.WriteLine($"BTCUSDT 26 periods x {close.Length}, {checks} checks, max {maxError:R}");
    return;
}

var rng = new Random(108);
double[] prices = Enumerable.Range(0, 610).Select(i => rng.Next(-500000, 500001) / 100.0).ToArray();
double[] gaps = (double[])prices.Clone();
gaps[0] = gaps[29] = gaps[30] = gaps[277] = double.NaN;
gaps[97] = double.NegativeInfinity;
gaps[600] = double.PositiveInfinity;
foreach (int p in Enumerable.Range(5, 26).Append(int.MinValue).Append(int.MaxValue))
{
    block.Period = p;
    int n = Math.Clamp(p, 5, 30);
    Test(prices, n, block.Execute(prices), "prices");
    Test(gaps, n, block.Execute(gaps), "gaps");
    var flat = Enumerable.Repeat(50312.5, 500).ToArray();
    Equal(block.Execute(flat), flat, "flat");
    var line = block.Execute(ramp);
    Check(line[n - 1] == (n + 1) / 2.0 && line[n] == (n + 3) / 2.0, "first full window");
}
block.Period = 14;
var all = block.Execute(gaps);
for (int n = 0; n <= gaps.Length; n++)
    Equal(block.Execute(gaps[..n]), all.Take(n).ToArray(), $"prefix {n}");
Test(prices, 14, block.Execute(prices), "reuse");
Console.WriteLine($"WindowTriangularMA {checks} checks, max {maxError:R}");
