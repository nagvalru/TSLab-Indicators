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

// Construct the response independently using half-integer offsets, cosine
// series coefficients and a direct, oldest-first sum in decimal arithmetic.
static decimal[] Kernel(int p, int taps, int kind)
{
    double[] a = kind switch
    {
        2 => [0.5, -0.5],
        3 => [0.54, -0.46],
        4 => [0.42, -0.5, 0.08],
        5 => [0.35875, -0.48829, 0.14128, -0.01168],
        _ => [1]
    };
    int n = 2 * (taps / 2) + 1;
    var result = new decimal[n];
    for (int k = 0; k < n; k++)
    {
        double mask = 0;
        for (int j = 0; j < a.Length; j++)
            mask += a[j] * double.CosPi(2.0 * j * k / n);
        double x = k - 0.5 * n;
        result[k] = (decimal)(mask * double.SinPi(x / p) / x);
    }
    return result;
}

var filter = new FirMovingAverage();
Require((filter.Periods, filter.Taps, filter.Window) == (7, 15, 4), "defaults");
Require(filter.Execute([]).Count == 0, "empty");
try { filter.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
var ramp = Enumerable.Range(0, 130).Select(i => (double)i).ToArray();
Near(filter.Execute(ramp)[100], 92.5);
var spike = new double[70];
spike[31] = 1;
var pulse = filter.Execute(spike);
Near(pulse[31], 0);
Near(pulse[38], pulse[39]);
Near(pulse.Sum(), 1);
Require(pulse[38] > 0.15 && pulse[46] == 0, "impulse peak and support");
var rand = new Random(6801);
var x = Enumerable.Range(0, 114).Select(i => rand.Next(-4000, 6000) / 8.0).ToArray();
var copy = x.ToArray();
int settings = 0, checks = 0;
for (int p = 3; p <= 15; p++)
for (int n = 7; n <= 25; n++)
for (int w = 1; w <= 5; w++)
{
    filter.Periods = p;
    filter.Taps = n;
    filter.Window = w;
    var weights = Kernel(p, n, w);
    decimal total = weights.Sum();
    int length = weights.Length;
    var y = filter.Execute(x);
    Require(y.Count == x.Length, "length");
    for (int i = 0; i < x.Length; i++)
    {
        decimal sum = 0;
        if (i >= length)
            for (int k = length - 1; k >= 0; k--)
                sum += (decimal)x[i - k] * weights[k];
        Near(y[i], i < length ? x[i] : (double)(sum / total));
        checks++;
    }
    foreach (int end in new[] { 1, length - 1, length, length + 1, 53, 113 })
    {
        Require(filter.Execute(x[..end]).SequenceEqual(y.Take(end)), "future data");
        checks += end;
    }
    if ((n & 1) == 0)
    {
        filter.Taps++;
        Require(filter.Execute(x).SequenceEqual(y), "even length");
    }
    foreach (var v in filter.Execute(Enumerable.Repeat(-13.25, 45).ToArray())) Near(v, -13.25);
    settings++;
}
Require(x.SequenceEqual(copy), "input mutated");
filter = new FirMovingAverage();
foreach (double missing in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    double[] gap = (double[])ramp.Clone();
    gap[2] = gap[41] = missing;
    var y = filter.Execute(Array.AsReadOnly(gap));
    for (int i = 0; i < y.Count; i++)
        Require(double.IsNaN(y[i]) == (i == 2 || i is 15 or 16 || i is >= 41 and <= 55), "gap");
}
filter.Taps = 25;
var step = filter.Execute(ramp.Select(z => z >= 60 ? 60.0 : 50.0).ToArray());
Require(step.Max() > 60 && step.Min() < 50, "signed weights");
Near(step[^1], 60);
filter.Taps = int.MaxValue;
filter.Periods = 0;
filter.Window = 0;
Require(filter.Execute(x).SequenceEqual(new FirMovingAverage { Taps = 25, Periods = 3, Window = 1 }.Execute(x)), "bounds");
Console.WriteLine($"FIR MA OK. {settings} settings, {checks} reference and prefix values plus edge cases.");
