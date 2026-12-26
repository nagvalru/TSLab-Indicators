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

// Integer SATL weights, in units of 10^-10. Independently accumulate the
// sum in decimal arithmetic, starting with the oldest price.
long[] taps =
[
    982862174, 975682269, 961401078, 940230544, 912437090, 878391006, 838544303,
    793406350, 743569346, 689666682, 632381578, 572428925, 510534242, 447468229,
    383959950, 320735368, 258537721, 198005183, 139807863, 84512448, 32639979,
    -15350359, -59060082, -98190256, -132507215, -161875265, -186164872, -205446727,
    -219739146, -229204861, -234080863, -234566315, -231017777, -223796900, -213300463,
    -199924534, -184126992, -166377699, -147139428, -126796776, -105938331, -84736770,
    -63841850, -43466731, -23956944, -5535180, 11421469, 26845693, 40471369,
    52380201, 62194591, 70340085, 76266453, 80376628, 83037666, 83694798,
    82901022, 80741359, 77543820, 73260526, 68163569, 62325477, 56078229,
    49516078, 161380976,
];

var f = new AdaptiveTrendLine();
var fast = new FastAdaptiveTrendLine();
Require(!f.DrawSATL, "Fast by default");
var prop = typeof(AdaptiveTrendLine).GetProperty(nameof(f.DrawSATL))!;
var spec = prop.CustomAttributes.Single(a => a.AttributeType.Name == "HandlerParameter");
Require(spec.NamedArguments.Any(a => a.MemberName == "NotOptimized" &&
    a.TypedValue.Value is true), "Keep DrawSATL out of optimization");

int checkedCount = 0;
void Check(double[] x)
{
    var copy = x.ToArray();
    f.DrawSATL = false;
    var a = f.Execute(Array.AsReadOnly(x));
    Require(a.SequenceEqual(fast.Execute(x)), "Fast mode differs from FATL");
    if (x.Length >= 40 && x.All(v => v == 50))
        for (int j = 39; j < Math.Min(65, x.Length); j++)
            Near(a[j], 49.999999995, "Double-counted the input in fast mode");
    f.DrawSATL = true;
    var y = f.Execute(Array.AsReadOnly(x));
    f.DrawSATL = false;
    Require(f.Execute(x).SequenceEqual(a), "Switching back to FATL");
    checkedCount += a.Count * 2;
    f.DrawSATL = true;
    Require(y.Count == x.Length && copy.SequenceEqual(x), "Input or length");
    for (int i = 0; i < x.Length; i++)
    {
        double expected = double.IsFinite(x[i]) ? x[i] : double.NaN;
        if (i >= 65)
        {
            decimal sum = 0;
            for (int j = i - 64; j <= i; j++)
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
var impulse = new double[150];
impulse[65] = 1;
Check(impulse);
var pulse = f.Execute(impulse);
Require(pulse[65] == 0.0982862174 && pulse[129] == 0.0161380976 && pulse[130] == 0, "Tap order");
var step = Enumerable.Range(0, 220).Select(i => i < 80 ? 50.0 : 60.0).ToArray();
Check(step);
var response = f.Execute(step);
Near(response[100], 62.297202333, "Overshoot");
Near(response[125], 58.701059997, "Retracement");
Near(response[144], 60.000000006, "Steady state");

foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    foreach (int i in new[] { 0, 1, 38, 39, 64, 65, 79, 181 })
    {
        var x = step.ToArray();
        x[i] = gap;
        Check(x);
    }

var max = f.Execute(Enumerable.Repeat(double.MaxValue / 2, 80).ToArray());
Near(max[65] / (double.MaxValue / 2), 1.0000000001, "Large constant");
var random = new Random(67);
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
Near(second[79] - first[79], 0.982862174, "Recalculate on input change");
Require(first.Take(79).SequenceEqual(second.Take(79)), "Prior values changed");
Console.WriteLine($"FATL/SATL OK. {checkedCount} reference and prefix values plus edge cases.");
