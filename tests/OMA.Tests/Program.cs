using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;

void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

// Independent form: apply the same time-varying EMA six times, then expand
// ((3E - E²) / 2)³. The block instead combines each pair before the next stage.
static double[] Expected(double[] x, int length, double speed, bool adaptive)
{
    var y = new double[x.Length];
    var ema = new decimal[6];
    int first = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (!double.IsFinite(x[i]))
        {
            first = i + 1;
            y[i] = double.NaN;
            continue;
        }
        decimal input = (decimal)x[i];
        if (first == i) Array.Fill(ema, input);
        decimal period = length;
        if (adaptive && length > 1 && i > first)
        {
            int span = (int)Math.Ceiling(length * 2.5m);
            int start = Math.Max(first, i - span);
            decimal sum = 0.00000000001m;
            for (int j = start + 1; j < i; j++) sum += Math.Abs(input - (decimal)x[j]);
            period = length / 2m + Math.Abs(input - (decimal)x[start]) * (2 * length) / sum;
            if (i - first < span) period = Math.Min(i - first, period);
        }
        decimal alpha = (2 + (decimal)speed) / (period + 1 + (decimal)speed);
        for (int j = 0; j < ema.Length; j++)
            input = ema[j] = input * alpha + ema[j] * (1 - alpha);
        y[i] = (double)((27 * (ema[2] - ema[3]) + 9 * ema[4] - ema[5]) / 8);
    }
    return y;
}

IList<double> Compare(double[] x, int n, double s, bool adaptive)
{
    var y = new OMA { Length = n, Speed = s, ERadaptive = adaptive }.Execute(x);
    var reference = Expected(x, n, s, adaptive);
    Check(y.Count == x.Length, "length");
    for (int i = 0; i < y.Count; i++)
    {
        if (double.IsNaN(reference[i])) Check(double.IsNaN(y[i]), "gap");
        else
        {
            double diff = Math.Abs(y[i] - reference[i]);
            maxError = Math.Max(maxError, diff);
            if (!(diff <= 1e-10 + Math.Abs(reference[i]) * 2e-13))
                throw new Exception($"bar={i} period={n} speed={s} adaptive={adaptive} expected={reference[i]:R} actual={y[i]:R}");
            checks++;
        }
    }
    return y;
}

var defaults = new OMA();
Check(defaults.Length == 15 && defaults.Speed == 0.5 && !defaults.ERadaptive, "defaults");
Check(defaults.Execute([]).Count == 0, "empty");
try { defaults.Execute(null!); throw new Exception("null should fail"); }
catch (ArgumentNullException) { checks++; }

double[] data = Enumerable.Range(0, 420).Select(i => Math.Round(100 + Math.Sin(i * 0.45) * 7 + i / 3.0, 3)).ToArray();
double[] gaps = [double.NaN, 0, 2, -1, double.PositiveInfinity, double.NaN, -4, 0, 3, 10, double.NegativeInfinity, 8, 8, 2];
double[] jump = [.. Enumerable.Repeat(50d, 170), .. Enumerable.Repeat(100d, 150), .. Enumerable.Repeat(0d, 160)];
foreach (bool adaptive in new[] { false, true })
{
    foreach (int n in new[] { 1, 2, 3, 15, 49, 50 })
    foreach (double s in new[] { -1.5, -0.5, 0, 0.5, 1, 2.5, 8, 10 })
    {
        var indicator = new OMA { Length = n, Speed = s, ERadaptive = adaptive };
        foreach (double price in new[] { 0, 100, -23.15, 1e-12, 1e306 })
            Check(indicator.Execute(Enumerable.Repeat(price, 300).ToArray()).All(y => y == price), "constant");
        var y = Compare(data, n, s, adaptive);
        if (n == 1) Check(y.SequenceEqual(data), "period one");
        Compare(gaps, n, s, adaptive);
        Compare(jump, n, s, adaptive);
        foreach (int size in new[] { 0, 1, 2, 3, 4, 5, 7, 37, 38, 39, 125, 126, 234, 419 })
            Check(indicator.Execute(data[..size]).SequenceEqual(y.Take(size)), "prefix");
        var restarted = indicator.Execute([.. data, double.NaN, .. data]);
        Check(restarted.Skip(data.Length + 1).SequenceEqual(y), "restart");
        Check(indicator.Execute(data.Select(v => v * 1e303).ToArray()).All(double.IsFinite), "large values");
    }
    foreach (int length in Enumerable.Range(1, 50))
        Compare(data[..132], length, 0.5, adaptive);
    foreach (int step in Enumerable.Range(-15, 116))
        Compare(data[..132], 15, step / 10.0, adaptive);
}
Check(new OMA { Length = -7 }.Execute(data).SequenceEqual(data), "lower bound");
Check(new OMA { Length = 52, Speed = 12 }.Execute(data).SequenceEqual(new OMA { Length = 50, Speed = 10 }.Execute(data)), "upper bounds");
Check(new OMA { Speed = double.NaN }.Execute(data).SequenceEqual(defaults.Execute(data)), "invalid speed");
Check(new OMA { Speed = -2 }.Execute(data).SequenceEqual(new OMA { Speed = -1.5 }.Execute(data)), "speed floor");
// With length 3, speed 0 and input 0, 1 the response is (0.625)^3.
Check(new OMA { Length = 3, Speed = 0 }.Execute([0, 1])[1] == 0.244140625, "single step");
Check(new OMA { Length = 3, Speed = 0, ERadaptive = true }.Execute([0, 1])[1] == 1, "short adaptive");

// The oldest quote differs while every interior quote equals today's price.
// Once the window is full, an arbitrary number of older flat bars must not affect the result.
double[] FlatStep(int prefix) => [.. Enumerable.Repeat(50d, prefix), .. Enumerable.Repeat(100d, 6)];
var early = Compare(FlatStep(600), 2, 0.5, true);
var late = Compare(FlatStep(1200), 2, 0.5, true);
Check(early.TakeLast(6).SequenceEqual(late.TakeLast(6)), "full adaptive window");
Check(Math.Abs(early[^2] - early[^3]) < 1e-9 && early[^1] == 100, "adaptive flat step");

// Optional local comparison against saved TSLab quotes and the original vvTSLtools block.
if (args.Length == 2)
{
    using var bars = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    using var saved = JsonDocument.Parse(File.ReadAllBytes(args[1]));
    var x = bars.RootElement.GetProperty("Src").EnumerateArray().Select(p => p.GetProperty("close").GetDouble()).ToArray();
    int total = 0;
    maxError = 0;
    foreach (var row in saved.RootElement.EnumerateArray())
    {
        int n = row.GetProperty("n").GetInt32();
        double s = row.GetProperty("s").GetDouble();
        bool adapt = row.GetProperty("adapt").GetBoolean();
        var orig = row.GetProperty("y").EnumerateArray().Select(p => p.GetDouble()).ToArray();
        var y = Compare(x, n, s, adapt);
        Check(y.Count == orig.Length, "archive length");
        var changed = Enumerable.Range(0, x.Length).Where(i => Math.Abs(y[i] - orig[i]) > 1e-8).ToList();
        Console.WriteLine($"n={n} s={s} adaptive={adapt} changed={changed.Count} last={changed.LastOrDefault(-1)}");
        total += x.Length;
    }
    Console.WriteLine($"Archive: {total} compared to independent reference, max error={maxError:R}");
}
Console.WriteLine($"OMA: {checks} checks passed, max error={maxError:R}");
