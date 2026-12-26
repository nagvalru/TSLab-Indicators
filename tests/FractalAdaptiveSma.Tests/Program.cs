using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}

static void Near(double a, double b)
{
    if (a.Equals(b)) return;
    Require(double.IsFinite(a) && double.IsFinite(b)
        && Math.Abs(a - b) <= 2e-11 * Math.Max(1, Math.Abs(b)), $"{a:R} vs {b:R}");
}

// Independent reference: walk oldest to newest, normalize differences,
// and sum only the active window. No prefix sums or previous outputs.
static double Value(double[] x, int i, int n, int speed)
{
    if (i < n) return 0;
    var strip = x[(i - n + 1)..(i + 1)];
    if (strip.Any(z => !double.IsFinite(z))) return double.NaN;
    double span = strip.Max() - strip.Min();
    double length = 0;
    if (span > 0)
        for (int j = 1; j < strip.Length; ++j)
            length += double.Hypot((strip[j] - strip[j - 1]) / span, 1d / n);

    double d = length > 0 ? 1 + Math.Log(2 * length, 2 * n - 2) : 0;
    if (d >= 2) return double.NaN;
    int period = (int)Math.Min(i, Math.Round(speed / (4 - 2 * d)));
    decimal sum = 0;
    for (int j = i + 1 - period; j <= i; ++j)
    {
        if (!double.IsFinite(x[j])) return double.NaN;
        sum += (decimal)x[j];
    }
    return (double)(sum / period);
}

var ma = new FractalAdaptiveSma();
Require(ma.normal_speed == 20 && ma.SMAperiod == 30, "defaults");
var x = Enumerable.Range(0, 262).Select(i => 90 + Math.Sin(i * 0.31) + i * 0.027 + i % 7 / 21d).ToArray();
double[] original = x.ToArray();
var ramp = Enumerable.Range(0, x.Length).Select(i => (double)i).ToArray();
var alternating = ramp.Select(i => i % 2 == 0 ? 60d : 80d).ToArray();
var flat = Enumerable.Repeat(50d, 66).ToArray();
var list = ma.Execute(ramp.ToList());
Near(list[30], 24);
Near(list[100], 94);
var edge = new FractalAdaptiveSma { SMAperiod = 10, normal_speed = 30 };
var spike = new double[] { 1e6, 60, 80, 60, 80, 60, 80, 60, 80, 60, 79 };
Near(edge.Execute(spike)[10], 69.9);
Require(ma.Execute(Array.Empty<double>()).Count == 0, "empty input");

int tested = 0, pairs = 0;
for (int n = 10; n <= 50; n++)
{
    for (int s = 10; s <= 30; s++)
    {
        var f = new FractalAdaptiveSma { normal_speed = s, SMAperiod = n };
        pairs++;
        var y = f.Execute(x);
        Require(y.Count == x.Length && y.Take(n).All(v => v == 0), "warm-up");
        for (int i = 0; i < x.Length; ++i)
        {
            Near(y[i], Value(x, i, n, s));
            ++tested;
        }
        foreach (int m in new[] { n - 1, n, n + 1, 150, x.Length - 1 })
            Require(y.Take(m).SequenceEqual(f.Execute(x[..m])), "prefix stability");
        Require(f.Execute(flat).Skip(n).All(v => v == 50), "flat range");
        Require(f.Execute(alternating).Skip(n).All(double.IsNaN), "D above two");
    }
}
Require(original.SequenceEqual(x), "input mutated");

foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] g = x.ToArray();
    g[56] = bad;
    g[190] = bad;
    var y = edge.Execute(g);
    Require(double.IsNaN(y[66]), "gap outside lookback but inside average");
    for (int i = 0; i < x.Length; ++i) Near(y[i], Value(g, i, 10, 30));
    var flatGap = flat.ToArray();
    flatGap[32] = bad;
    var tail = ma.Execute(flatGap);
    Require(tail.Skip(32).Take(30).All(double.IsNaN) && tail[62] == 50, "gap recovery");
}

var almost = ramp.Select(i => i % 2 == 0 ? 60 : i % 29 == 0 ? 82d : 80d).ToArray();
var z = ma.Execute(almost);
for (int i = 30; i < z.Count; ++i) Near(z[i], Value(almost, i, 30, 20));
Near(ma.Execute(Enumerable.Repeat(double.MaxValue, 42).ToArray())[^1], double.MaxValue);
Require(new FractalAdaptiveSma { SMAperiod = -1, normal_speed = 500 }.Execute(x)
    .SequenceEqual(edge.Execute(x)), "bounds");
Console.WriteLine($"FRASMA OK: {pairs} settings, {tested} values plus prefixes, gaps and degeneracies.");
