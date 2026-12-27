using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
double maxError = 0;
static double[] Expected(double[] x, int period, int smooth, int window)
{
    var y = new double[x.Length];
    var samples = new Queue<decimal>();
    decimal last = 0, range = 0;
    int width = window <= smooth ? window : Math.Max(smooth / 2, 1);
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            samples.Clear();
            y[i] = double.NaN;
            continue;
        }
        decimal price = (decimal)x[i];
        if (samples.Count == 0)
        {
            last = price;
            range = 0;
        }
        samples.Enqueue(price);
        if (samples.Count > width) samples.Dequeue();
        range = ((smooth - 1) * range + 2 * (samples.Max() - samples.Min())) / (smooth + 1);
        decimal next = ((period - 1) * last + 2 * price) / (period + 1);
        last = Math.Max(price - range, Math.Min(price + range, next));
        y[i] = (double)last;
    }
    return y;
}

void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    ++checks;
}

var block = new StepEma();
Check(block.EMAperiod == 30 && block.ERangePeriod == 14 && block.ERangeWindow == 8, "defaults");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
Check(block.Execute([42]).Single() == 42, "first");
Check(block.Execute(Enumerable.Repeat(50d, 2048).ToArray()).All(y => y == 50), "flat");
var extremes = new[] { double.MaxValue, -double.MaxValue, double.MaxValue, 0, 0, 0 };
Check(block.Execute(extremes).All(double.IsFinite), "opposite extremes");
void Verify(double[] x, int p, int s, int w, bool prefixes = false)
{
    block.EMAperiod = p;
    block.ERangePeriod = s;
    block.ERangeWindow = w;
    var copy = x.ToArray();
    var y = block.Execute(x);
    var reference = Expected(x, p, s, w);
    Check(y.Count == x.Length && copy.SequenceEqual(x), "input");
    for (int i = 0; i < x.Length; ++i)
    {
        if (double.IsFinite(reference[i]))
        {
            double error = Math.Abs(y[i] - reference[i]);
            maxError = Math.Max(maxError, error);
            if (error > 1e-8 || !double.IsFinite(y[i]))
                throw new Exception($"bar {i}, EMA {p}, range {s}, width {w}: {y[i]:R} vs {reference[i]:R}");
            ++checks;
        }
        else Check(double.IsNaN(y[i]), "gap");
        if (prefixes) Check(block.Execute(x[..(i + 1)]).SequenceEqual(y.Take(i + 1)), "changed history");
    }
    if (p == 1 || s == 1 || w == 1)
        Check(x.Select(t => double.IsFinite(t) ? t : double.NaN).SequenceEqual(y), "identity");
}

double[] pulse = [100, 100, 100, 100, 110, 100, 100, 100, 100, 100, 100];
double[] signs = [2, 0, -2, 0, 2, 0, 1, -1, 0, double.NaN, 0, 0, 1, -9, 2, 4,
    double.PositiveInfinity, double.NegativeInfinity, 11, 12, 12, 12, 12, 12];
for (int p = 1; p <= 60; ++p)
    for (int s = 1; s <= 30; ++s)
        for (int w = 1; w <= 20; ++w)
            Verify(signs, p, s, w);

foreach (var (p, s, w) in new[] { (30,14,8), (1,14,8), (3,1,8), (30,14,1), (3,3,7), (60,30,20), (3,3,3), (3,3,2) })
{
    Verify(pulse, p, s, w, true);
    Verify(signs, p, s, w, true);
    Verify(Enumerable.Range(-2500, 5000).Select(i => (double)i).ToArray(), p, s, w);
}
if (args.Length > 0)
{
    var x = JsonDocument.Parse(File.ReadAllBytes(args[0])).RootElement.GetProperty("Src").EnumerateArray()
        .Select(e => e.GetProperty("close").GetDouble()).ToArray();
    var output = new List<object>();
    foreach (var (p, s, w) in new[] { (30,14,8), (60,30,20), (1,14,8), (30,14,1), (3,3,2), (3,1,8),
        (3,1,1), (3,3,3), (3,3,7), (30,14,20), (5,5,2), (50,14,8), (50,14,4), (50,14,12), (50,30,8) })
    {
        Verify(x, p, s, w);
        output.Add(new { p, s, w, y = block.Execute(x) });
    }
    if (args.Length > 1) File.WriteAllText(args[1], JsonSerializer.Serialize(output));
}
Console.WriteLine($"StepEma: {checks} checks passed, max error vs decimal {maxError:R}");
