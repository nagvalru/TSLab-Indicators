using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

var security = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)security;
var block = new AccelerationBands();
int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}

void Set(double[] h, double[] l)
{
    feed.Bars = new IDataBar[h.Length];
    for (int i = 0; i < h.Length; ++i)
        feed.Bars[i] = new DataBar(new DateTime(2026, 12, 10).AddMinutes(i), h[i], h[i], l[i], l[i], 100, 0);
}

// Direct formula for each uninterrupted run. All prices used in the ordinary
// reference series have at most two decimal places. Compute the expansion in decimal.
double[] Expected(int n, int method, int line, double factor)
{
    var y = new double[feed.Bars.Length];
    var data = new List<double>();
    var hull = new List<double>();
    int lag = (int)Math.Round((n - 1) / 2.0);
    int half = (int)Math.Round(n / 2.0), root = (int)Math.Round(Math.Sqrt(n));
    double alpha = 2.0 / (n + 1);
    double Wma(List<double> a, int length)
    {
        double sum = 0;
        for (int k = 1; k <= length; k++)
            sum += k * a[a.Count - length + k - 1];
        return sum * 2 / (length * (length + 1));
    }

    for (int i = 0; i < y.Length; i++)
    {
        var b = feed.Bars[i];
        if (!double.IsFinite(b.High) || !double.IsFinite(b.Low))
        {
            data.Clear();
            hull.Clear();
            y[i] = double.NaN;
            continue;
        }
        decimal h = (decimal)b.High, l = (decimal)b.Low;
        decimal change = h + l == 0 ? 0 : (decimal)factor * (h - l) / ((h + l) / 2);
        double x = (double)(line == 1 ? h + h * change : l - l * change);
        data.Add(x);
        int r = Math.Min(data.Count, n);
        double mean = 0;
        for (int j = 0; j < r; ++j) mean += data[data.Count - r + j] / r;
        double last = data.Count > 1 ? y[i - 1] : x;
        switch (method)
        {
            case 0:
                y[i] = mean;
                break;
            case 1:
                y[i] = (1 - alpha) * last + alpha * x;
                break;
            case 2:
                y[i] = data.Count <= n ? mean : ((n - 1) * last + x) / n;
                break;
            case 3:
                y[i] = Wma(data, r);
                break;
            case 4:
                double center = (r - 1) / 2.0, xy = 0, xx = 0;
                for (int j = 0; j < r; j++)
                {
                    xy += (j - center) * (data[data.Count - r + j] - mean);
                    xx += (j - center) * (j - center);
                }
                y[i] = r == 1 ? x : mean + center * xy / xx;
                break;
            case 5:
                y[i] = data.Count <= n ? x : (3 * last - y[i - 2] + alpha * (x - last)) / 2;
                break;
            case 6:
                double value = 0, weights = 0;
                for (int j = 0; j < r; j++)
                {
                    double w = Math.Sin(Math.PI * (j + 1) / (n + 1));
                    value += data[data.Count - r + j] * w;
                    weights += w;
                }
                y[i] = r < n ? x : value / weights;
                break;
            case 7:
                y[i] = data.Count <= lag + 1 ? x :
                    alpha * (2 * x - data[^(lag + 1)]) + (1 - alpha) * last;
                break;
            case 8:
                // The shared HullMA starts its first source window at index 1.
                if (data.Count >= n && i >= n)
                    hull.Add(2 * Wma(data, half) - Wma(data, n));
                y[i] = hull.Count < root ? double.NaN : Wma(hull, root);
                break;
        }
    }
    return y;
}

void Compare(int n, int mode, int line, double factor, bool prefixes = false)
{
    block.MaPeriod = n;
    block.MaMode = mode;
    block.Factor = factor;
    block.BandMode = line;
    var target = Expected(n, mode, line, factor);
    var actual = block.Execute(security);
    Check(actual.Count == target.Length, "length");
    for (int i = 0; i < actual.Count; i++)
    {
        if (!actual[i].Equals(target[i]) && !(Math.Abs(actual[i] - target[i]) <= 1e-8))
            throw new Exception($"n={n} mode={mode} line={line} factor={factor} i={i}: {actual[i]:R} vs {target[i]:R}");
        checks++;
    }

    if (!prefixes) return;
    var bars = feed.Bars;
    foreach (int length in new[] { 0, 1, n - 1, n, n + 1, n + 5, 48, 73 })
    {
        feed.Bars = bars[..length];
        Check(block.Execute(security).SequenceEqual(actual.Take(length)), "history changed");
    }
    feed.Bars = bars;
}

Check(block.BandMode == 1 && block.MaMode == 2 && block.Factor == 2 && block.MaPeriod == 20, "defaults");
Check(block.Execute(security).Count == 0, "empty");
Set(Enumerable.Repeat(202d, 70).ToArray(), Enumerable.Repeat(198d, 70).ToArray());
Check(block.Execute(security).All(t => Math.Abs(t - 210.08) < 1e-12), "constant upper");
block.BandMode = 2;
Check(block.Execute(security).All(t => Math.Abs(t - 190.08) < 1e-12), "constant lower");

var h = Enumerable.Range(0, 97).Select(i => 50100 + (i * 617 % 2997) / 100.0).ToArray();
var l = Enumerable.Range(0, 97).Select(i => 50070 - (i * 283 % 3700) / 100.0).ToArray();
Set(h, l);
for (int n = 10; n <= 20; n++)
for (int mode = 0; mode <= 8; mode++)
for (int width = 10; width <= 30; width++)
for (int line = 1; line <= 2; line++)
    Compare(n, mode, line, width / 10.0, width == 20);

h[0] = l[0] = h[33] = l[33] = 0;
h[28] = 1;
l[28] = -1;
h[46] = double.NaN;
l[49] = double.NaN;
Set(h, l);
for (int mode = 0; mode <= 8; mode++)
for (int line = 1; line <= 2; line++)
    Compare(20, mode, line, 2, true);

Set(new double[72], new double[72]);
for (int mode = 0; mode <= 8; mode++)
for (int line = 1; line <= 2; line++)
    Compare(20, mode, line, 2);

Set([2.02e-16, 1.0, 0.0], [1.98e-16, -1.0, 0.0]);
block.BandMode = 1;
block.MaMode = 0;
block.MaPeriod = 1;
var tiny = block.Execute(security);
Check(Math.Abs(tiny[0] / 2.1008e-16 - 1) < 1e-14 && tiny[1] == 1 && tiny[2] == 0, "relative range");
block.BandMode = 0;
Check(block.Execute(security).All(double.IsNaN), "no center line");
block.BandMode = 1;
block.MaMode = 9;
Check(block.Execute(security).All(double.IsNaN), "invalid method");

if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = doc.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    Set(bars.Select(b => b.GetProperty("high").GetDouble()).ToArray(),
        bars.Select(b => b.GetProperty("low").GetDouble()).ToArray());
    for (int n = 10; n <= 20; n++)
    for (int mode = 0; mode <= 8; mode++)
    for (int line = 1; line <= 2; line++)
    foreach (double factor in new[] { 1.0, 2.0, 3.0 })
        Compare(n, mode, line, factor);
}
Console.WriteLine($"AccelerationBands: {checks} checks passed.");

public class Stub : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
