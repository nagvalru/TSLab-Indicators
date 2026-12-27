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

static double[] Reference(double[] x, int type)
{
    double[] cycles = [1.25, 2.5, 3.75, 6.25];
    decimal[] w = new decimal[39];
    for (int j = 0; j < w.Length; j++)
    {
        double a = j / 39.0 * (cycles[type] * Math.PI);
        w[j] = a == 0 ? 1 : (decimal)(Math.Sin(Math.PI * a) / (Math.PI * a));
    }
    decimal total = w.Sum();
    var y = new double[x.Length];
    for (int i = 0; i < y.Length; i++)
    {
        if (i < 38)
        {
            y[i] = double.IsFinite(x[i]) ? x[i] : double.NaN;
            continue;
        }
        decimal sum = 0;
        bool valid = true;
        for (int k = i - 38; k <= i; k++)
        {
            if (!double.IsFinite(x[k])) { valid = false; break; }
            sum += (decimal)x[k] * w[i - k];
        }
        y[i] = valid ? (double)(sum / total) : double.NaN;
    }
    return y;
}

var block = new UllMA();
Check(block.Type == 1, "default");
var ramp = Enumerable.Range(1, 150).Select(i => (double)i).ToArray();
double[] pulse = new double[200];
pulse[99] = 1;
var rnd = new Random(111);
var prices = Enumerable.Range(0, 1024).Select(_ => 50000 + 150 * rnd.NextDouble()).ToArray();
var saved = prices.ToArray();
var bad = prices[..240];
bad[42] = double.NaN;
bad[93] = double.PositiveInfinity;
bad[150] = double.NegativeInfinity;
double[] flat = Enumerable.Repeat(50312.5, 420).ToArray();
double[] at39 = [38.88177859014839, 38.79590106534547, 38.7350776094879, 38.68465697871192];
foreach (int p in new[] { 0, 1, 2, 3, int.MinValue, int.MaxValue })
{
    block.Type = p;
    int type = Math.Clamp(p, 0, 3);
    Equal(block.Execute(flat), flat, "constant");
    var extreme = Enumerable.Repeat(-double.MaxValue, 39).ToArray();
    extreme[^1] = double.MaxValue;
    double unitResult = Reference(extreme.Select(v => v / double.MaxValue).ToArray(), type)[^1];
    Check(Math.Abs(block.Execute(extreme)[^1] / double.MaxValue - unitResult) < 1e-13, "large range");
    var leadingGap = ramp[..45];
    leadingGap[0] = double.NaN;
    Equal(block.Execute(leadingGap), Reference(leadingGap, type), "gap in first window", 1e-12);
    Equal(block.Execute(prices), Reference(prices, type), "price", 1e-8);
    Equal(block.Execute(pulse), Reference(pulse, type), "pulse", 1e-13);
    var values = block.Execute(ramp);
    Equal(values, Reference(ramp, type), "ramp", 1e-12);
    Equal(values.Take(38).ToArray(), ramp[..38], "warmup");
    Check(Math.Abs(values[38] - at39[type]) < 1e-12, "first complete window");
    var full = block.Execute(bad);
    Equal(full, Reference(bad, type), "gaps", 1e-8);
    Check(full.Count(double.IsNaN) == 3 * 39 && double.IsFinite(full[81]), "gap length");
    for (int n = 0; n <= bad.Length; n++)
        Equal(block.Execute(bad[..n]), full.Take(n).ToArray(), "prefix");
    Equal(block.Execute(prices), Reference(prices, type), "reuse", 1e-8);
    Equal(prices, saved, "input unchanged");
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var x = file.RootElement.GetProperty("Src").EnumerateArray().Select(q => q.GetProperty("close").GetDouble()).ToArray();
    var rows = new List<object>();
    for (int p = 0; p < 4; p++)
    {
        block.Type = p;
        var y = block.Execute(x);
        Equal(y, Reference(x, p), "BTC " + p, 1e-8);
        rows.Add(new { p, y });
    }
    if (args.Length > 1) File.WriteAllText(args[1], JsonSerializer.Serialize(rows));
}
Console.WriteLine($"UllMA: {checks} checks passed, max error {maxError:R}.");
