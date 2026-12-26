using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}

static void Near(double a, double b, string test)
{
    Require(a.Equals(b) || (double.IsFinite(a) && double.IsFinite(b)
        && Math.Abs(a - b) <= 2e-12 * Math.Max(1, Math.Abs(b))), $"{test}: {a:R} vs {b:R}");
}

// The 39 published taps as integers in units of 10^-10. Accumulate in
// decimal, oldest first, independently of the double-precision implementation.
long[] taps =
[
    4360409450, 3658689069, 2460452079, 1104506886, -54034585, -760367731, -933058722, -670110374,
    -190795053, 259609206, 502044896, 477818607, 249252327, -47706151, -272432537, -338917071,
    -244141482, -55774838, 128149838, 226522218, 208778257, 100299086, -36771622, -136744850,
    -160483392, -108597376, -16060704, 69480557, 110573605, 95711419, 40444064, -23824623,
    -67093714, -72003400, -47717710, 5541115, 7860160, 130129076, 40364019,
];

var f = new FastAdaptiveTrendLine();
int checkedCount = 0;
void Check(double[] x)
{
    var copy = x.ToArray();
    var y = f.Execute(Array.AsReadOnly(x));
    Require(y.Count == x.Length && copy.SequenceEqual(x), "Input or length");
    for (int i = 0; i < x.Length; i++)
    {
        double expected = double.IsFinite(x[i]) ? x[i] : double.NaN;
        if (i >= 39)
        {
            decimal sum = 0;
            for (int j = i - 38; j <= i; j++)
            {
                if (!double.IsFinite(x[j])) { expected = double.NaN; break; }
                sum += (decimal)x[j] * taps[i - j];
                expected = (double)(sum / 10000000000m);
            }
        }
        Near(y[i], expected, $"Reference at {i}");
        checkedCount++;
    }

    foreach (int n in new[] { 0, 1, 21, 38, 39, 40, 41, 63, 64, 65, 66, 100, 145, 190, 500, 930, 2100 })
    {
        if (n > x.Length) break;
        Require(y.Take(n).SequenceEqual(f.Execute(x[..n])), $"Prefix {n}");
        checkedCount += n;
    }
}

foreach (int n in new[] { 0, 1, 2, 38, 39, 40, 41, 63, 64, 65, 66, 100 })
    Check(Enumerable.Repeat(50.0, n).ToArray());
var impulse = new double[120];
impulse[39] = 1;
Check(impulse);
var pulse = f.Execute(impulse);
Require(pulse[39] == 0.436040945 && pulse[77] == 0.0040364019 && pulse[78] == 0, "Tap order");
var step = Enumerable.Range(0, 220).Select(i => i < 80 ? 50.0 : 60.0).ToArray();
Check(step);
var response = f.Execute(step);
Near(response[83], 61.584057479, "Overshoot");
Near(response[88], 58.975691014, "Retracement");
Near(response[118], 59.999999994, "Steady state");

foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    foreach (int i in new[] { 0, 1, 38, 39, 79, 181 })
    {
        var x = step.ToArray();
        x[i] = gap;
        Check(x);
    }

var max = f.Execute(Enumerable.Repeat(double.MaxValue, 80).ToArray());
Near(max[39] / double.MaxValue, 0.9999999999, "Large constant");
var random = new Random(66);
for (int q = 0; q < 12; q++)
{
    var x = Enumerable.Range(0, 2300).Select(i => 48000 + i * 0.125 + random.Next(-9000, 9000) / 8.0).ToArray();
    Check(x);
    Check(x.Select(v => -v).ToArray());
}

var mutable = Enumerable.Repeat(42.0, 80).ToList();
var first = f.Execute(mutable);
mutable[79] = 52;
var second = f.Execute(mutable);
Near(second[79] - first[79], 4.36040945, "Recalculate on input change");
Require(first.Take(79).SequenceEqual(second.Take(79)), "Prior values changed");
Console.WriteLine($"FATL OK. {checkedCount} reference and prefix values plus edge cases.");
