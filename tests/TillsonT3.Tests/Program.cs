using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;
var t = new TillsonT3();
var m = new AllAverages { MAType = 20 };
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}

// Independent reference: nest three generalized DEMAs in decimal arithmetic.
// No coefficients or intermediate EMAs are shared with the production code.
static double[] Reference20(double[] x, int n, double factor, bool original = true)
{
    decimal period = Math.Max(1, n), v = (decimal)factor;
    if (!original) period = (period + 1) / 2;
    var state = new decimal[6];
    var result = new double[x.Length];
    bool first = true;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            result[i] = double.NaN;
            first = true;
            continue;
        }
        decimal value = (decimal)x[i];
        if (first) Array.Fill(state, value);
        first = false;
        for (int j = 0; j < 6; j += 2)
        {
            decimal a = state[j] = ((period - 1) * state[j] + 2 * value) / (period + 1);
            decimal b = state[j + 1] = ((period - 1) * state[j + 1] + 2 * a) / (period + 1);
            value = (1 + v) * a - v * b;
        }
        result[i] = (double)value;
    }
    return result;
}

IList<double> Compare(double[] x, int n, double v, bool original)
{
    (t.T3Period, t.T3Hot, t.T3Original) = (n, v, original);
    var y = t.Execute(x);
    var expected = Reference20(x, n, v, original);
    Check(y.Count == x.Length, "length");
    for (int i = 0; i < x.Length; i++)
    {
        double err = y[i].Equals(expected[i]) ? 0 : Math.Abs(y[i] - expected[i]);
        if (!(err < 1e-8)) throw new Exception($"{n}, {v}, {original}, {i}: {y[i]:R} vs {expected[i]:R}");
        checks++;
        maxError = Math.Max(maxError, err);
    }
    if (original || n % 2 == 1)
    {
        m.MaPeriod = original ? n : n / 2 + 1;
        m.MaParam1 = v;
        Check(y.SequenceEqual(m.Execute(x)), "method 20 equivalence");
    }
    return y;
}

Check((t.T3Period, t.T3Hot, t.T3Original) == (14, 0.7, true), "defaults");
Check(t.Execute([]).Count == 0, "empty");
Check(t.Execute([42]).Single() == 42, "first");
Check(t.Execute([20, 21])[1] is > 20 and < 21, "second bar must retain the first price");
double[] path = [20, 21, 22, double.NaN, 0, 0, 3, 0, -4, double.PositiveInfinity,
    double.NegativeInfinity, 11, 0, 18, 19, 20, -1, 0, 0, 0, 0, 2, 9];
var copy = path.ToArray();
var pulse = Enumerable.Range(0, 211).Select(i => i == 12 ? 100.0 : 0).ToArray();
double[] flat = Enumerable.Repeat(50.0, 100).ToArray();
var saved = new List<object>();
double[]? btc = args.Length == 0 ? null : JsonDocument.Parse(File.ReadAllBytes(args[0])).RootElement
    .GetProperty("Src").EnumerateArray().Select(p => p.GetProperty("close").GetDouble()).ToArray();

foreach (bool original in new[] { true, false })
foreach (int n in Enumerable.Range(5, 76))
foreach (int step in Enumerable.Range(0, 21))
{
    double v = step / 20.0;
    var y = Compare(path, n, v, original);
    Check(y[4] == 0 && y[11] == 11, "gap recovery");
    Check(t.Execute(flat).SequenceEqual(flat), "flat");
    foreach (int count in new[] { 0, 1, 2, 4, 5, 10, 11, 12, 20 })
        Check(t.Execute(path[..count]).SequenceEqual(y.Take(count)), "prefix");
    if (step is 0 or 14 or 20)
        Compare(pulse, n, v, original);
    if (btc != null)
    {
        var line = Compare(btc, n, v, original);
        if (n is 5 or 13 or 14 or 50 or 79 or 80 && step is 0 or 14 or 20)
            saved.Add(new { n, v, original, y = line });
    }
}
Check(path.SequenceEqual(copy), "input");
foreach (bool original in new[] { true, false })
{
    Compare(path, 1, 0.7, original);
    Compare(path, int.MaxValue, 0.7, original);
    double max = double.MaxValue;
    t.T3Period = 14;
    Check(t.Execute([max, max, max]).All(x => x == max), "largest constant");
    Check(t.Execute([max, -max, max, -max]).All(double.IsFinite), "opposite extremes");
}
var normal = Compare(pulse, 14, 0.7, true);
var fast = Compare(pulse, 14, 0.7, false);
Check(fast[12] > normal[12], "faster response");
foreach (int n in new[] { 7, 8 })
    Check(fast[12] != Compare(pulse, n, 0.7, true)[12], "fractional period");
if (btc != null) File.WriteAllText(args[1], JsonSerializer.Serialize(saved));
Console.WriteLine($"TillsonT3: {checks} checks passed, max error vs decimal {maxError:R}, saved {saved.Count} series.");
