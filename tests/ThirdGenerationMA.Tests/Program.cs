using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}

// Independent series calculations: decimal EMA or direct interval sums.
// Shift the finished averages, not the input, using only earlier samples.
static double[] Expected(double[] x, int mode, int n, int m)
{
    decimal?[] Pass(decimal?[] input, int period, int lag)
    {
        var result = new decimal?[input.Length];
        decimal[] sums = new decimal[input.Length + 1], weights = new decimal[input.Length + 1];
        int start = 0;
        decimal ema = 0;
        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] is not decimal value)
            {
                start = i + 1;
                continue;
            }
            if (mode == 2)
            {
                ema = i == start ? value : ((period - 1m) * ema + 2 * value) / (period + 1m);
                result[i] = ema;
                continue;
            }
            sums[i + 1] = sums[i] + value;
            weights[i + 1] = weights[i] + (i + 1m) * value;
            int end = i - lag + 1;
            if (end <= start) continue;
            int left = Math.Max(start, end - period);
            decimal length = end - left;
            decimal total = sums[end] - sums[left];
            result[i] = mode == 3
                ? (weights[end] - weights[left] - left * total) * 2 / (length * (length + 1))
                : total / length;
        }
        return result;
    }
    var a = Pass(x.Select(v => double.IsFinite(v) ? (decimal?)v : null).ToArray(), n, mode == 1 ? m : 0);
    var b = Pass(a, m, mode == 1 ? m / 2 : 0);
    decimal lambda = (decimal)n / m;
    decimal alpha = lambda * (n - 1) / (n - lambda);
    return a.Zip(b, (u, v) => u.HasValue && v.HasValue
        ? (double)((alpha + 1) * u.Value - alpha * v.Value) : double.NaN).ToArray();
}

var block = new ThirdGenerationMA();
Check((block.MA_Method, block.MA_Period, block.MA_Sampling_Period) == (2, 220, 50), "defaults");
IList<double> Compare(double[] x, int mode, int n, int m)
{
    (block.MA_Method, block.MA_Period, block.MA_Sampling_Period) = (mode, n, m);
    var y = block.Execute(x);
    var expected = Expected(x, mode, n, m);
    Check(y.Count == x.Length, "length");
    for (int i = 0; i < x.Length; ++i)
    {
        double err = expected[i].Equals(y[i]) ? 0 : Math.Abs(expected[i] - y[i]);
        if (!(err < 1e-8)) throw new Exception($"{mode} {n} {m} #{i}: {expected[i]:R} vs {y[i]:R}");
        checks++;
        maxError = Math.Max(maxError, err);
    }
    return y;
}

double[] ramp = Enumerable.Range(1, 800).Select(i => (double)i).ToArray();
double[] flat = Enumerable.Repeat(50d, 550).ToArray();
double[] mixed = Enumerable.Range(0, 906).Select(i => i switch
{
    75 or 417 => double.NaN, 76 => double.NegativeInfinity, 310 => double.PositiveInfinity,
    _ => i % 23 - 11.0
}).ToArray();
double[] saved = mixed.ToArray();
double[] step = Enumerable.Range(0, 800).Select(i => i < 400 ? 10d : 20d).ToArray();
var sets = new[] { (5, 5), (5, 50), (20, 5), (21, 5), (50, 20), (200, 50), (220, 50), (300, 5), (300, 50) };
foreach (int mode in Enumerable.Range(0, 4))
foreach (var (n, m) in sets)
{
    foreach (var x in new double[][] { [], [9], [4, 1], [4, 1, 6, 2, 7], flat, step, ramp, mixed })
    {
        var y = Compare(x, mode, n, m);
        foreach (int count in new[] { 0, 1, 2, m, n, n + m, 475, 799 }.Where(i => i <= x.Length))
            Check(block.Execute(x[..count]).SequenceEqual(y.Take(count)), "prefix");
        Check(block.Execute(x).SequenceEqual(y), "rerun");
        if (x == flat)
        {
            int delay = mode == 1 ? m + m / 2 : 0;
            Check(y.Take(delay).All(double.IsNaN) && y.Skip(delay).All(a => a == 50), "constant");
        }
        if (x == ramp && mode is 0 or 3)
            Check(Math.Abs(y[^1] - 800) < 1e-10, "linear lag cancellation");
    }
}
Check(mixed.SequenceEqual(saved), "input");
foreach (int mode in Enumerable.Range(0, 4))
foreach (int n in Enumerable.Range(5, 296))
foreach (int m in Enumerable.Range(5, 46))
    Compare([10, 0, -2, 4, 1, 4, 0, 3, 5, 6, 2, 1], mode, n, m);

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var x = data.RootElement.GetProperty("Src").EnumerateArray().Select(p => p.GetProperty("close").GetDouble()).ToArray();
    var rows = new List<object>();
    foreach (int mode in Enumerable.Range(0, 4))
    foreach (var (n, m) in sets)
        rows.Add(new { mode, n, m, y = Compare(x, mode, n, m) });
    File.WriteAllText(args[1], JsonSerializer.Serialize(rows, new JsonSerializerOptions
        { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
}
Console.WriteLine($"ThirdGenerationMA: {checks} checks passed, maximum error vs decimal {maxError:R}.");
