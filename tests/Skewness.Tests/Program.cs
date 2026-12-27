using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
void Near(double got, double expected, string label)
{
    if (!(double.IsNaN(got) && double.IsNaN(expected)) && !(Math.Abs(got - expected) < 1e-10))
        throw new InvalidOperationException($"{label}: got {got:R}, expected {expected:R}");
    ++checks;
}

// Independent decimal reference using raw moments of translated samples.
// Translation here keeps all the decimal powers within the available range.
static double Reference(double[] values, int end, int n)
{
    if (end < n) return double.NaN;
    decimal a = 0, b = 0, c = 0;
    for (int j = end - n; j < end; j++)
    {
        if (!double.IsFinite(values[j])) return double.NaN;
        decimal value = (decimal)(values[j] - values[end - n]);
        a += value;
        b += value * value;
        c += value * value * value;
    }
    decimal mean = a / n, variance = b / n - mean * mean;
    decimal third = c / n - 3 * mean * b / n + 2 * mean * mean * mean;
    if (variance == 0) return double.NaN;
    return (double)third / Math.Pow((double)variance, 1.5);
}

var block = new Skewness();
Check(block.AsPeriod == 15, "default");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
block.AsPeriod = 5;
Check(block.Execute([1, 2, 3, 4]).All(double.IsNaN), "short");
Near(block.Execute([0, 0, 0, 0, 5])[4], 1.5, "positive, first full window");
Near(block.Execute([0, 0, 0, 0, -5])[4], -1.5, "negative");
Near(block.Execute([1, 2, 3, 4, 5])[4], 0, "symmetric");
Near(block.Execute([7, 7, 7, 7, 7, 7])[5], double.NaN, "flat");
Near(block.Execute([0, 0, 0, 0, double.Epsilon])[4], 1.5, "subnormal");
Near(block.Execute([-double.MaxValue, 0, 0, 0, double.MaxValue])[4], 0, "full finite range");
Near(block.Execute([-1e300, 1e300, 1e300, 1e300, 1e300])[4], -1.5, "extreme");
Near(block.Execute([1e-250, 1e-250, 1e-250, 1e-250, 2e-250])[4], 1.5, "tiny");
foreach (int p in new[] { -1, 0, 4, 61, int.MaxValue })
{
    try
    {
        new Skewness { AsPeriod = p }.Execute([1, 2]);
        throw new Exception("Invalid period accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

void Matrix(double[] values)
{
    var copy = (double[])values.Clone();
    var inverse = values.Select(x => -x).ToArray();
    foreach (int n in Enumerable.Range(5, 56))
    {
        var indicator = new Skewness { AsPeriod = n };
        var y = indicator.Execute(values);
        var flipped = indicator.Execute(inverse);
        Check(y.Count == values.Length, "length");
        for (int i = 0; i < values.Length; ++i)
        {
            Near(y[i], Reference(values, i + 1, n), $"period {n} bar {i + 1}");
            Near(flipped[i], -y[i], "reflection");
        }
        foreach (int length in new[] { 1, n - 1, n, n + 1, values.Length - 1 })
            Check(indicator.Execute(values[..length]).SequenceEqual(y.Take(length)), "append");
        var tail = values[^n..];
        Check(indicator.Execute(tail)[^1].Equals(y[^1]), "no stale observations");
    }
    Check(values.SequenceEqual(copy), "input unchanged");
}

var rng = new Random(135);
var data = Enumerable.Range(0, 360).Select(i => rng.Next(-48, 48) / 16.0).ToArray();
Matrix(data);
Matrix(data.Select(x => 1e12 + x / 16).ToArray());
var scaled = data.Select(x => 1e12 + x * 4).ToArray();
for (int n = 5; n <= 60; n++)
{
    block.AsPeriod = n;
    Check(block.Execute(scaled).SequenceEqual(block.Execute(data)), "translation and scale");
    var rising = Enumerable.Range(0, n).Select(i => (double)i).ToArray();
    Check(block.Execute(rising)[^1] == 0, "evenly spaced values");
    var isolated = new double[n + 1];
    isolated[0] = 100;
    Near(block.Execute(isolated)[n - 1], (n - 2) / Math.Sqrt(n - 1), "one jump");
    Near(block.Execute(isolated)[n], double.NaN, "jump expired");
}
data[0] = double.NaN;
data[92] = double.NegativeInfinity;
data[93] = double.PositiveInfinity;
Array.Fill(data, 7.0, 170, 70);
Matrix(data);
foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    var json = file.RootElement;
    var close = json.GetProperty("Src").EnumerateArray().Select(x => x.GetProperty("close").GetDouble()).ToArray();
    Matrix(close);
    Matrix(close.Select((x, i) => x - close[Math.Max(0, i - 1)]).ToArray());
    foreach (int n in new[] { 5, 15, 60 })
    {
        block.AsPeriod = n;
        var line = block.Execute(close);
        var mean = json.GetProperty($"Mean{n}").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        var sigma = json.GetProperty($"Sigma{n}").EnumerateArray().Select(x => x.GetDouble()).ToArray();
        for (int i = n - 1; i < close.Length; i++)
        {
            double sd = sigma[i] * Math.Sqrt((n - 1.0) / n);
            double sum = 0;
            for (int j = i + 1 - n; j <= i; j++) sum += Math.Pow((close[j] - mean[i]) / sd, 3);
            Check(Math.Abs(line[i] - sum / n) < 1e-8, "SMA/StDev reference");
        }
    }
    Console.WriteLine($"Lab bars={close.Length}, close and momentum passed for 56 periods.");
}
Console.WriteLine($"Skewness passed {checks} checks.");
