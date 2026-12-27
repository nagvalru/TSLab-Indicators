using System.Text.Json;
using System.Text.Json.Serialization;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    checks++;
}
var block = new AllAverages();
Check((block.MAType, block.MaPeriod, block.MaPeriod2, block.MaParam1, block.MaParam2) == (2, 10, 0, 0, 0), "defaults");
var rng = new Random(51);
var prices = Enumerable.Range(0, 400).Select(i => 100 + 5 * Math.Sin(i / 10.0) + rng.NextDouble()).ToArray();
void Near(double actual, double expected)
    => Check(actual.Equals(expected) || Math.Abs(actual - expected) < 1e-10, $"{actual} != {expected}");

foreach (int n in new[] { 1, 2, 3, 5, 10, 20, 50 })
foreach (int mode in Enumerable.Range(0, 26))
foreach (var (delay, a, b) in new[] { (0, 0.0, 0.0), (1, 0.5, 0.8), (2, 3.0, 0.5), (20, 10.0, 10.0) })
{
    block.MAType = mode;
    block.MaPeriod = n;
    block.MaPeriod2 = delay;
    block.MaParam1 = a;
    block.MaParam2 = b;
    var x = prices.ToArray();
    var y = block.Execute(x);
    Check(y.Count == x.Length && x.SequenceEqual(prices), "input and length");
    foreach (int length in new[] { 0, 1, 2, 3, n - 1, n, n + 1, n * 2, 79, 159, 200, 320, 399 })
    {
        var prefix = block.Execute(x[..length]);
        Check(prefix.SequenceEqual(y.Take(length)), $"prefix: method {mode} n={n} length={length}");
    }
    foreach (var other in new[] { new double[210], Enumerable.Repeat(100d, 210).ToArray(),
        Enumerable.Range(0, 210).Select(i => i == 45 ? double.NaN : i < 100 ? 1.0 : -1.0).ToArray() })
        Check(block.Execute(other).Count == other.Length, "short or missing");
    Check(block.Execute(x).SequenceEqual(y), "independent runs");
}

var simple = new AllAverages { MaPeriod = 3 };
double[] sample = [2, 4, 6, 8, 10, 12];
double[] ema = [2, 3, 4.5, 6.25, 8.125, 10.0625];
Check(simple.Execute(sample).SequenceEqual(ema), "EMA weight 1/2");
simple.MAType = 0;
Check(simple.Execute(sample).SequenceEqual([2d, 3, 4, 6, 8, 10]), "SMA");
simple.MAType = 24;
Check(simple.Execute(sample).SequenceEqual([2d, 3, 4, 6, 8, 10]), "SMA fallback");
simple.MAType = 1;
simple.MaPeriod2 = 1;
Check(simple.Execute(sample).SequenceEqual([double.NaN, 2, 3, 4, 6, 8]), "no forward padding");
simple.MAType = 3;
Near(simple.Execute(sample)[3], (4 + 2 * 6 + 3 * 8) / 6.0);
simple.MAType = 5;
Check(simple.Execute(sample).Take(3).All(double.IsNaN), "no future Hull seed");
simple.MAType = 7;
Near(simple.Execute(sample)[4], 10);
simple.MAType = 9;
simple.MaParam1 = 0.5;
Near(simple.Execute(sample)[3], (2 + 3 * 4 + 3 * 6 + 8) / 8.0);
// Method 9 uses n + 1 samples in reverse chronological order.
// Evaluate the curve independently by de Casteljau interpolation.
static double DeCasteljau(double[] x, int end, int n, double t)
{
    var v = new double[n + 1];
    for (int j = 0; j <= n; j++) v[j] = x[end - j];
    for (int size = n; size > 0; size--)
        for (int j = 0; j < size; j++)
            v[j] = (1 - t) * v[j] + t * v[j + 1];
    return v[0];
}

// The first sample anchors the entire calculation. Use a separate sum of
// deviations as a reference instead of accumulating scaled increments.
var kalman = new AllAverages { MAType = 13 };
double[] jump = [100, 110, 110, 100, 90, 100];
var initial = kalman.Execute(jump);
Check(initial.Count == jump.Length && initial[0] == 0, "Kalman initial zero");
Near(initial[1], 101.1);
Near(initial[2], 101.2);
Near(initial[3], 100.2);
Near(initial[4], 99.1);
Near(initial[5], 100.1);
Check(kalman.Execute(jump[1..])[1] == 110, "changing the first input changes later values");
var level = Enumerable.Repeat(110d, 1001).ToArray();
level[0] = 100;
Near(kalman.Execute(level)[1000], 201);
Check(kalman.Execute([10, 10, 10]).SequenceEqual(new[] { 0d, 10, 10 }), "flat");
Check(kalman.Execute([10, double.NaN, 12]).Skip(1).All(double.IsNaN), "missing value in sum");
for (int p = 1; p <= 10; p++)
for (int q = 1; q <= 10; q++)
{
    double k = p / 10d, sharpness = q / 10d;
    kalman.MaParam1 = k;
    kalman.MaParam2 = sharpness;
    var filtered = kalman.Execute(prices);
    double sum = 0;
    for (int i = 1; i < prices.Length; i++)
    {
        double delta = prices[i] - prices[0];
        sum += delta;
        Near(filtered[i], prices[0] + delta * Math.Sqrt(k * sharpness) / 10 + k * sum / 100);
    }
    kalman.MaPeriod = 50;
    kalman.MaPeriod2 = 5;
    Check(filtered.SequenceEqual(kalman.Execute(prices)), "Kalman ignores both periods");
    Check(kalman.Execute(prices[..237]).SequenceEqual(filtered.Take(237)), "Kalman closed bars");
    kalman.MaPeriod = 10;
    kalman.MaPeriod2 = 0;
}
Check(initial.SequenceEqual(kalman.Execute(jump)), "zeros default to ones");
foreach (bool first in new[] { true, false })
{
    kalman.MaParam1 = first ? 0 : 0.3;
    kalman.MaParam2 = first ? 0.8 : 0;
    var fallback = kalman.Execute(jump);
    if (first) kalman.MaParam1 = 1;
    else kalman.MaParam2 = 1;
    Check(fallback.SequenceEqual(kalman.Execute(jump)), "independent Kalman defaults");
}

var bezier = new AllAverages { MAType = 9 };
double[] bezierRamp = Enumerable.Range(0, 100).Select(i => (double)i).ToArray();
double[] stepInput = Enumerable.Range(0, 100).Select(i => i == 51 ? 1d : 0d).ToArray();
int pairs = 0;
for (int n = 3; n <= 50; n++)
{
    bezier.MaPeriod = n;
    var x = prices[..(n + 9)];
    for (int hundredths = 0; hundredths <= 100; hundredths++)
    {
        double t = hundredths / 100.0;
        bezier.MaParam1 = t;
        var y = bezier.Execute(x);
        Check(y.Count == x.Length && y.Take(n).All(v => v == 0), "Bezier warm-up");
        for (int i = n; i < y.Count; i++)
            Near(y[i], DeCasteljau(x, i, n, t));
        Near(bezier.Execute(bezierRamp)[^1], bezierRamp[^1] - n * t);
        Check(bezier.Execute(x[..(n + 1)]).SequenceEqual(y.Take(n + 1)), "Bezier prefix");
        pairs++;
    }
    bezier.MaParam1 = 0;
    Check(bezier.Execute(x).Skip(n).SequenceEqual(x.Skip(n)), "Bezier newest");
    bezier.MaParam1 = 1;
    Check(bezier.Execute(x).Skip(n).SequenceEqual(x.Take(x.Length - n)), "Bezier oldest");
}
bezier.MaPeriod = 9;
bezier.MaParam1 = 0.5;
var response = bezier.Execute(stepInput);
Near(response.Sum(), 1);
Near(response[55], 126.0 / 512);
Near(response[56], response[55]);
Check(response[50] == 0 && response[61] == 0, "Bezier impulse support");
var gapInput = bezierRamp.ToArray();
gapInput[60] = double.NaN;
var gapResponse = bezier.Execute(gapInput);
Check(gapResponse.Skip(60).Take(10).All(double.IsNaN) && double.IsFinite(gapResponse[70]), "Bezier missing price");
Console.WriteLine($"Bezier: {pairs} settings checked against de Casteljau interpolation");

simple.MAType = 10;
Check(simple.Execute(sample).Take(4).SequenceEqual(sample.Take(4)), "DEMA warm-up");
Near(simple.Execute(sample)[4], 2 * ema[4] - 6.5);
simple.MAType = 13;
simple.MaParam1 = 0;
Near(simple.Execute(sample)[2], 2 + 4 * 0.1 + (2 + 4) * 0.01);
simple.MAType = 25;
// Method 25 used to start at zero and could diverge at high speeds.
Check(simple.Execute(sample).SequenceEqual(new double[] {2, 4, 6, 6, 6, 6}), "zero speed holds the seed");
var rma = new AllAverages { MAType = 25, MaPeriod = 3, MaParam1 = 1.5 };
Check(rma.Execute([100, 103, 103, 102]).SequenceEqual([100d,103,103,103]), "balanced RSI holds last average");
Check(rma.Execute([100,100,100,100,102,101,101]).SequenceEqual([100d,100,100,100,101.5,101.5,101.5]), "equal nonzero gain and loss");
Check(rma.Execute([100,101,102,103,104]).SequenceEqual([100d,101,102,102.75,103.6875]), "rising");
Check(rma.Execute([100,99,98,97,96]).SequenceEqual([100d,99,98,97.25,96.3125]), "falling");
foreach (double gap in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
{
    var part = rma.Execute([1,2,3,7,gap,9,10,11,12,13]);
    Check(double.IsNaN(part[4]) && part.Skip(5).SequenceEqual(rma.Execute([9,10,11,12,13])), "gap recovery");
}
rma.MaPeriod = 1;
Check(rma.Execute([double.MaxValue, -double.MaxValue, 0]).All(double.IsFinite), "opposite extremes");
rma.MaParam1 = 5;
Check(rma.Execute([100,101,102,103,104,105]).SequenceEqual([100d,101,102,103,104,105]), "fast saturated gain");
Check(rma.Execute([105,104,103,102,101,100]).SequenceEqual([105d,104,103,102,101,100]), "fast saturated loss");

double[] Reference25(double[] x, int period, double speed)
{
    var result = new double[x.Length];
    double up = 0, down = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        double step = i == 0 ? 0 : x[i] - x[i-1];
        double alpha = i < period ? 1.0/(i+1) : 2.0/(period+1);
        up = (1-alpha)*up + alpha*Math.Max(step,0);
        down = (1-alpha)*down + alpha*Math.Max(-step,0);
        double rsi = up == down ? 50 : down == 0 ? 100 : 100 - 100/(1 + up/down);
        double weight = Math.Min(1, speed * Math.Abs(rsi/100 - 0.5));
        result[i] = i < period ? x[i] : (1-weight)*result[i-1] + weight*x[i];
    }
    return result;
}
for (int n = 1; n <= 30; n++)
{
    rma.MaPeriod = n;
    for (int j = 1; j <= 50; j++)
    {
        rma.MaParam1 = j/10.0;
        var y = rma.Execute(prices);
        var expected = Reference25(prices,n,j/10.0);
        for (int i=0;i<prices.Length;i++)
        {
            Near(y[i],expected[i]);
            if (i>=n) Check(y[i] >= Math.Min(y[i-1],prices[i]) && y[i]<=Math.Max(y[i-1],prices[i]),"bounded");
        }
        Check(rma.Execute(Enumerable.Repeat(100d,100).ToArray()).All(v=>v==100),"constant");
        var revised=(double[])prices.Clone();
        revised[65]+=450;
        var update=rma.Execute(revised);
        Check(update.Take(65).SequenceEqual(y.Take(65)), "earlier outputs");
        var reference=Reference25(revised,n,j/10.0);
        for(int i=65;i<prices.Length;i++)Near(update[i],reference[i]);
    }
}
simple.MAType = 23;
simple.MaPeriod = 1;
Check(simple.Execute(sample).SequenceEqual(sample), "zero lag");

// Important method-specific behavior also covered without the local compatibility data.
var example = new AllAverages { MaPeriod = 10 };
double[] steady = Enumerable.Repeat(100d, 100).ToArray();
double[] ramp = Enumerable.Range(1, 150).Select(i => (double)i).ToArray();
example.MAType = 4;
var phaseZero = example.Execute(prices);
Check(phaseZero.Take(70).SequenceEqual(prices.Take(70)), "JMA passes the first n+60 bars");
example.MaParam1 = 10;
Check(phaseZero.SequenceEqual(example.Execute(prices)), "phase uses integer division");
example.MaParam1 = 0;
example.MAType = 6;
Check(example.Execute(ramp).Take(12).SequenceEqual(ramp.Take(12)), "AMA start");
example.MAType = 8;
Near(example.Execute(ramp)[10], 6.5);
example.MAType = 11;
Near(example.Execute(ramp)[10], 10 + 2.0 / 11);
example.MAType = 12;
Check(example.Execute(ramp).Take(2).All(v => v == 0), "Gaussian order");
example.MAType = 14;
Near(example.Execute(ramp)[2], 0.1 + (1 - Math.Sqrt(0.1)) + 2);
example.MAType = 15;
Check(example.Execute(steady).All(v => v == 100), "NMA on flat input");
example.MAType = 16;
Check(example.Execute(ramp).Skip(1).Take(48).SequenceEqual(ramp.Skip(1).Take(48)), "NonLagMA seed");
example.MAType = 18;
Near(example.Execute(steady)[12], 100);
example.MAType = 19;
Near(example.Execute(steady)[22], 100);
example.MAType = 20;
Near(example.Execute(ramp)[1], 1 + Math.Pow(2.0 / 11, 3));
double[] gap20 = [20, 21, 22, double.NaN, 13, 14, 17, 15, 20, 0];
foreach (double v in new[] { 0.0, 0.7, 1.0, 10.0 })
{
    var t3 = new AllAverages { MAType = 20, MaPeriod = 14, MaParam1 = v };
    var y = t3.Execute(gap20);
    var expected = Reference20(gap20, 14, v);
    for (int i = 0; i < gap20.Length; ++i) Near(y[i], expected[i]);
    Check(y[4] == 13 && t3.Execute(steady).All(x => x == 100), "T3 reset and constant");
}
example.MAType = 21;
Check(example.Execute(steady).SequenceEqual(steady), "VIDYA flat input");

static double[] Reference21(IList<double> source, int period, double parameter)
{
    int n = Math.Max(1, period);
    int length = parameter == 0 ? 30 : Math.Max(1, (int)Math.Round(parameter));
    var result = new double[source.Count];
    int first = 0;
    for (int i = 0; i < source.Count; i++)
    {
        if (!double.IsFinite(source[i]))
        {
            first = i + 1;
            result[i] = double.NaN;
        }
        else if (i - first < n || i - first < length)
            result[i] = source[i];
        else
        {
            double gains = 0, losses = 0;
            for (int j = i; j > i - n; j--)
            {
                double diff = source[j] - source[j - 1];
                if (diff > 0) gains += diff;
                else losses -= diff;
            }
            double ratio = gains + losses == 0 ? 0 : Math.Abs(gains - losses) / (gains + losses);
            double a = 2 * ratio / (length + 1.0);
            result[i] = a * source[i] + (1 - a) * result[i - 1];
        }
    }
    return result;
}
{
    var vidya = new AllAverages { MAType = 21, MaPeriod = 3, MaParam1 = 1 };
    // First complete window has gains of 6 and losses of 4. Using only
    // the latest move would give 12 instead of 10 + 2/5.
    Near(vidya.Execute([10, 14, 10, 12])[3], 10 + 2.0 / 5);
    vidya.MaParam1 = 3;
    double[] pause = [10, 10, 10, 18, 18, 18, 18, 18, 20, 18, 18];
    var series = vidya.Execute(pause);
    Near(series[5], 17);
    Near(series[7], 17);
    Near(series[8], 18.5);
    Near(series[9], 18.5);
    Near(series[10], 18.5);
    double[] split = [.. prices[..78], .. pause, .. Enumerable.Repeat(18d, 62),
        20, -4, 0, double.NaN, .. prices[..80], double.PositiveInfinity,
        double.NegativeInfinity, .. prices[90..171]];
    for (int n = 1; n <= 60; ++n)
    for (int length = 1; length <= 60; ++length)
    {
        vidya.MaPeriod = n;
        vidya.MaParam1 = length;
        var a = vidya.Execute(split);
        var r = Reference21(split, n, length);
        for (int i = 0; i < a.Count; ++i) Near(a[i], r[i]);
        if (length == 30)
        {
            vidya.MaParam1 = 0;
            Check(a.SequenceEqual(vidya.Execute(split)), "VIDYA implicit EMA period");
        }
    }
    vidya.MaPeriod = 9;
    foreach (double value in new[] { 0.1, 2.5, 3.5, 29.5, 60d })
    {
        vidya.MaParam1 = value;
        var y = vidya.Execute(split);
        var expected = Reference21(split, 9, value);
        for (int i = 0; i < y.Count; ++i) Near(y[i], expected[i]);
        for (int i = 0; i <= split.Length; i++)
            Check(vidya.Execute(split[..i]).SequenceEqual(y.Take(i)), "VIDYA history");
    }
    vidya.MaPeriod = int.MaxValue;
    Check(vidya.Execute(prices).SequenceEqual(prices), "VIDYA insufficient data");
    vidya.MaPeriod = 2;
    vidya.MaParam1 = 1;
    Near(vidya.Execute([1e25, 0, 0, 1, 2])[3], 1);
    double huge = double.MaxValue;
    Near(vidya.Execute([-huge, 0, huge])[2], huge);
    Near(vidya.Execute([huge, -huge, huge])[2], -huge);
}
example.MAType = 22;
Near(example.Execute(ramp)[9], 5.5);
Near(example.Execute(ramp)[10], 6.05);
Near(example.Execute(ramp)[11], 6.645);

static double[] Reference22(IList<double> source, int period)
{
    int n = Math.Max(1, period);
    decimal total = 0, average = 0;
    int first = 0;
    var result = new double[source.Count];
    for (int i = 0; i < source.Count; i++)
    {
        if (!double.IsFinite(source[i]))
        {
            total = 0;
            first = i + 1;
            result[i] = double.NaN;
            continue;
        }
        decimal price = (decimal)source[i];
        if (i - first < n)
        {
            total += price;
            average = total / (i + 1 - first);
        }
        else average = ((n - 1) * average + price) / n;
        result[i] = (double)average;
    }
    return result;
}

{
    var wilder = new AllAverages { MAType = 22, MaPeriod = 3 };
    Check(wilder.Execute([4, 10, 4, 10, 2]).Take(3).SequenceEqual([4d, 7, 6]), "Wilder seed");
    Near(wilder.Execute([4, 10, 4, 10, 2])[3], 22d / 3);
    Near(wilder.Execute([double.MaxValue, -double.MaxValue])[1], 0);
    var values = prices.Concat(new[] { double.NaN, 0, 0, 0, 10, double.PositiveInfinity })
        .Concat(ramp).Concat(Enumerable.Repeat(-1d, 120)).ToArray();
    foreach (int n in Enumerable.Range(1, 60))
    {
        wilder.MaPeriod = n;
        var y = wilder.Execute(values);
        var expected = Reference22(values, n);
        for (int i = 0; i < y.Count; i++) Near(y[i], expected[i]);
        foreach (int length in new[] { n - 1, n, n + 1, 400, 401, 405, 406, 407, 406 + n })
            Check(y.Take(length).SequenceEqual(wilder.Execute(values[..length])), "Wilder unchanged prefix");
        var impulse = new double[n + 2];
        impulse[0] = 100;
        var decay = wilder.Execute(impulse);
        Near(decay[n - 1], 100d / n);
        Near(decay[n], 100d / n * (n - 1) / n);
    }
}

// MEMA uses a coefficient, independent of all period settings. Evaluate
// the expanded recurrence with decimal arithmetic for the reference.
static double[] Reference14(IList<double> x, double a)
{
    decimal f = !double.IsFinite(a) || a <= 0 ? 0.1m : (decimal)Math.Clamp(a, 0.01, 1);
    decimal root = 1m;
    for (int j = 0; j < 12; ++j) root = (root + f / root) / 2m;
    var output = new double[x.Count];
    decimal prev = 0, older = 0;
    int count = 0;
    for (int i = 0; i < x.Count; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            count = 0;
            output[i] = double.NaN;
            continue;
        }
        decimal price = (decimal)x[i];
        decimal value = count < 2 ? price : f * price + (2 - f - root) * prev + (root - 1) * older;
        older = prev;
        prev = value;
        output[i] = (double)value;
        ++count;
    }
    return output;
}
{
    var m = new AllAverages { MAType = 14 };
    double[] gap = [0, -1, 5, double.NaN, 12, 14, -3, double.PositiveInfinity, double.NegativeInfinity, 0, 0, 1];
    double[] memaJump = [100, 100, .. Enumerable.Repeat(110d, 500)];
    double[] mixed = [.. prices, .. gap, .. memaJump];
    Check(m.Execute([]).Count == 0 && m.Execute([4d]).Single() == 4, "MEMA short input");
    var memaResponse = m.Execute(memaJump);
    Near(memaResponse[2], 101);
    Near(memaResponse[11], 111.30966763631265);
    Near(memaResponse[^1], 110);
    Check(m.Execute(gap).Skip(4).Take(3).SequenceEqual(m.Execute([12d, 14, -3])), "MEMA recovery");
    foreach (double a in Enumerable.Range(1, 100).Select(i => i / 100.0)
        .Concat([0, 0.001, -1, 1.1, 2, 6, 10, double.NaN, double.PositiveInfinity, double.NegativeInfinity]))
    {
        m.MaParam1 = a;
        var actual = m.Execute(mixed);
        var expected = Reference14(mixed, a);
        for (int i = 0; i < expected.Length; ++i) Near(actual[i], expected[i]);
        foreach (int length in new[] { 1, 2, 3, 399, 404, 405, 406, 409, 450, 900 })
            Check(m.Execute(mixed[..length]).SequenceEqual(actual.Take(length)), "MEMA closed prefix");
        m.MaPeriod = 51;
        m.MaPeriod2 = 4;
        m.MaParam2 = 6;
        Check(m.Execute(mixed).SequenceEqual(actual), "MEMA only uses MaParam1");
        Check(m.Execute(Enumerable.Repeat(-2d, 60).ToArray()).All(y => y == -2), "MEMA constant");
    }
    m.MaParam1 = 0.1;
    Check(m.Execute(memaJump).SequenceEqual(memaResponse), "MEMA default and independence");
    double big = double.MaxValue;
    foreach (double a in new[] { 1d, 2, 6, 10 })
    {
        m.MaParam1 = a;
        double[] extremes = [big, -big, 1, -big, big, 0, -1, 2];
        Check(m.Execute(extremes).SequenceEqual(extremes), "MEMA identity and upper bound");
        Check(m.Execute(memaJump).SequenceEqual(memaJump), "MEMA no divergence above one");
    }
    m.MaParam1 = 0.25;
    Check(m.Execute([-big, -big, big])[2] == -big / 2, "MEMA finite difference recovery");
    Check(m.Execute([-big, big, big, 10, 11, 12]).Skip(2).SequenceEqual([double.NaN, 10, 11, 11.75]),
        "MEMA restart after unrepresentable result");
}

// NMA uses the relative size and age of one-bar moves, independent
// of their direction. A direct, chronological calculation is the oracle.
static double[] Reference15(double[] x, int period, double smoothing)
{
    int s = smoothing <= 0 ? 1 : (int)Math.Round(smoothing);
    int[] weights = s switch { <= 0 => [1], 1 => [1,1,1], 2 => [1,2,2,1], _ => [1,2,3,3,2,1] };
    var raw = new double[x.Length];
    var result = new double[x.Length];
    int start = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (x[i] <= 0 || !double.IsFinite(x[i]))
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        double numerator = 0, denominator = 0;
        for (int j = Math.Max(start + 1, i - period + 1); j <= i; j++)
        {
            double move = Math.Abs(Math.Log(x[j] / x[j-1]));
            numerator += move * (Math.Sqrt(i-j+1) - Math.Sqrt(i-j));
            denominator += move;
        }
        double a = denominator > 0 ? numerator / denominator : 0;
        raw[i] = i == start ? x[i] : a * x[i] + (1-a) * raw[i-1];
        double sum = 0;
        int divisor = 0;
        for (int j = 0; j < weights.Length && j <= i - start; j++)
        {
            sum += raw[i-j] * weights[j];
            divisor += weights[j];
        }
        result[i] = sum / divisor;
    }
    return result;
}

{
    var m = new AllAverages { MAType = 15, MaPeriod = 1, MaParam1 = 1 };
    double[] tiny = [50004.7, 50004.7, 50004.7, 50004.8, 50005, 50005.2];
    var actual = m.Execute(tiny);
    for (int i = 0; i < tiny.Length; ++i)
        Near(actual[i], tiny.Skip(Math.Max(i - 2, 0)).Take(3).Average());
    foreach (int k in new[] {1,2,3,9})
    {
        m.MaParam1 = k;
        foreach (double value in new[] {100d, double.Epsilon, double.MaxValue})
            Check(m.Execute(Enumerable.Repeat(value, 80).ToArray()).All(y => y == value), "NMA constant");
        Check(m.Execute([double.MaxValue, double.Epsilon, 3, double.MaxValue, 2]).All(double.IsFinite), "NMA extreme prices");
        double[] input = [100, 103, 107, 108, 104, 100, 105, 100, 100, 100, 100, 100, 100];
        foreach (double gap in new[] {0d, -5d, double.NaN, double.NegativeInfinity, double.PositiveInfinity})
        {
            double[] interrupted = [10, 11, 12, 14, gap, .. input];
            var y = m.Execute(interrupted);
            Check(double.IsNaN(y[4]) && y.Skip(5).SequenceEqual(m.Execute(input)), "NMA fresh start");
        }
    }
    double[] series = [100, 100, 100, 100, 100.0001, 103, 103, 99, 99, 99, 98, 97, 81, 110, 0, 27, 24, 21, .. prices[..100]];
    for (int n = 1; n <= 60; n++)
    foreach (double s in new double[] {0, 0.5, 1, 1.5, 2, 2.5, 3, 4, 5, 6, 7, 8, 9})
    {
        m.MaPeriod = n;
        m.MaParam1 = s;
        var y = m.Execute(series);
        var target = Reference15(series, n, s);
        for (int i = 0; i < y.Count; i++) Near(y[i], target[i]);
        foreach (int len in new[] { 1, 2, n, n+1, 15, 16, 17, 100 })
            Check(m.Execute(series[..len]).SequenceEqual(y.Take(len)), "NMA prefix");
    }
}

// Evaluate each uninterrupted stretch with a direct weighted sum and
// full-length histories for the filter, independent of the circular buffers.
static double[] Reference16(double[] x, int n, double filter, double deviation)
{
    var y = x.Select(v => double.IsFinite(v) ? v : double.NaN).ToArray();
    if (n < 3 || 5L*n - 1 >= x.Length) return y;
    const double pi = 3.1415926535;
    int length = 5*n - 1;
    var weights = new double[length - 1];
    for (int lag = 0; lag < weights.Length; lag++)
    {
        double phase = lag < n - 1 ? lag / (n - 2d) : 1 + 7d * (lag - n + 2) / (4*n - 1);
        weights[lag] = Math.Cos(phase * pi) / (phase <= .5 ? 1 : 1 + 3*pi*phase);
    }
    double weight = weights.Sum();
    var moves = new double[x.Length];
    var residuals = new double[x.Length];
    int first = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (!double.IsFinite(x[i])) { first = i + 1; continue; }
        if (i - first < length) continue;
        double total = 0;
        for (int j = 0; j < weights.Length; j++) total += weights[j] * x[i-j];
        y[i] = total / weight * (1 + deviation / 100);
        if (filter <= 0) continue;
        moves[i] = Math.Abs(y[i] - y[i-1]);
        var delta = moves[i] - moves[(i-n+1)..(i+1)].Average();
        residuals[i] = delta * delta;
        var threshold = filter * Math.Sqrt(residuals[(i-n+1)..(i+1)].Average());
        if (moves[i] < threshold) y[i] = y[i-1];
    }
    return y;
}

{
    var m = new AllAverages { MAType = 16 };
    double[] data = [.. prices, .. prices.Reverse()];
    var flat = Enumerable.Repeat(100d, data.Length).ToArray();
    foreach (int n in Enumerable.Range(1, 100))
    {
        m.MaPeriod = n;
        m.MaParam1 = m.MaParam2 = 0;
        Check(m.Execute(flat).SequenceEqual(flat), $"NonLagMA flat n={n}");
        foreach (var (f, d) in new[] { (0d, 0d), (.1, 0), (1, .1), (10, 5) })
        {
            m.MaParam1 = f;
            m.MaParam2 = d;
            var expected = Reference16(data, n, f, d);
            var output = m.Execute(data);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            foreach (int len in new[] { 1, 5*n-2, 5*n-1, 5*n, 5*n+1 })
                Check(m.Execute(data[..len]).SequenceEqual(output.Take(len)), "NonLagMA prefix");
        }
    }
    foreach (int n in new[] { 1, 2, 3, 14, 50, 100 })
    foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        m.MaPeriod = n;
        m.MaParam1 = 1;
        m.MaParam2 = .1;
        var output = m.Execute([.. data, missing, .. data]);
        Check(double.IsNaN(output[data.Length]), "NonLagMA gap");
        Check(output.Skip(data.Length + 1).SequenceEqual(m.Execute(data)), "NonLagMA restart");
    }
}

// Scale both sides of the triangular kernel to integer weights.
// k=1 is the newest price. Compute each window independently in decimal.
static double[] Reference17(double[] data, int length)
{
    int n = Math.Max(1, length);
    var result = new double[data.Length];
    int first = 0;
    for (int i = 0; i < data.Length; i++)
    {
        if (!double.IsFinite(data[i]))
        {
            result[i] = double.NaN;
            first = i + 1;
        }
        else if (i - first + 1 < n) result[i] = data[i];
        else
        {
            decimal total = 0, sum = 0;
            for (int j = i - n + 1; j <= i; j++)
            {
                int k = i - j + 1;
                decimal w = Math.Min(k * (2m * n + 3), (decimal)n * (n + 1 - k));
                total += (decimal)data[j] * w;
                sum += w;
            }
            result[i] = (double)(total / sum);
        }
    }
    return result;
}

{
    var quick = new AllAverages { MAType = 17, MaPeriod = 3 };
    double[] spike = [0, 0, 0, 0, 0, 0, 0, 9, 0, 0, 0];
    double[] expected = [0, 0, 0, 0, 0, 0, 0, 4.5, 3, 1.5, 0];
    var line = quick.Execute(spike);
    for (int i = 0; i < line.Count; i++) Near(line[i], expected[i]);
    Near(quick.Execute([2, 4, 6])[2], 14.0 / 3);
    quick.MaPeriod = 2;
    Near(quick.Execute([-double.MaxValue, double.MaxValue])[1] / double.MaxValue, 1.0 / 3);
    double[] test = [.. prices, 0, 5, -12, 0, double.NaN, .. ramp, double.PositiveInfinity,
                     .. ramp.Reverse(), double.NegativeInfinity, .. prices];
    foreach (int n in Enumerable.Range(0, 21).Concat([50, 100, 200, int.MaxValue]))
    {
        quick.MaPeriod = n;
        var reference = Reference17(test, n);
        var output = quick.Execute(test);
        for (int i = 0; i < test.Length; i++) Near(output[i], reference[i]);
        if (n <= 1) Check(quick.Execute(prices).SequenceEqual(prices), "QuickMA identity");
        Check(quick.Execute(steady).All(v => v == 100), "QuickMA constant");
        foreach (int length in new[] { 0, 1, 2, 3, 13, 14, 15, 20, 100, 405, 407, 506 })
            Check(quick.Execute(test[..length]).SequenceEqual(output.Take(length)), "QuickMA prefix");
    }
}

static double[] Reference18(double[] data, int length)
{
    int n = Math.Max(1, length);
    var result = new double[data.Length];
    int first = 0;
    for (int i = 0; i < data.Length; i++)
    {
        if (!double.IsFinite(data[i]))
        {
            result[i] = double.NaN;
            first = i + 1;
        }
        else if (i - first + 1 < n) result[i] = data[i];
        else
        {
            // Sum oldest first. Use cosine about the window centre.
            decimal total = 0, sum = 0;
            for (int k = 0; k < n; k++)
            {
                decimal w = (decimal)Math.Cos(Math.PI * (k - (n - 1) * 0.5) / (n + 1.0));
                total += (decimal)data[i - n + 1 + k] * w;
                sum += w;
            }
            result[i] = (double)(total / sum);
        }
    }
    return result;
}

{
    var sine = new AllAverages { MAType = 18, MaPeriod = 1 };
    Check(sine.Execute(prices).SequenceEqual(prices), "SineWMA one bar");
    sine.MaPeriod = 2;
    Check(sine.Execute([2,4,8,10]).SequenceEqual([2d,3,6,9]), "SineWMA two bars");
    Near(sine.Execute([double.MaxValue,-double.MaxValue])[1], 0);
    sine.MaPeriod = 5;
    var impulse = sine.Execute([0,0,0,0,1,0,0,0,0,0]);
    double[] kernel = [0.5, Math.Sqrt(3) / 2, 1, Math.Sqrt(3) / 2, 0.5];
    for (int k = 0; k < 5; k++) Near(impulse[4+k], kernel[k] / (2 + Math.Sqrt(3)));
    Near(impulse[9], 0);
    Near(sine.Execute([1,2,3,4,5])[4], 3);
    foreach (int n in Enumerable.Range(1,30).Concat(new[] {31,32,49,50,51,100,101,150,199,200}))
    {
        sine.MaPeriod = n;
        var flat = Enumerable.Repeat(50_000.3, 440).ToArray();
        Check(sine.Execute(flat).SequenceEqual(flat), $"SineWMA flat {n}");
        var series = prices.Concat(new[] {double.NaN, 0, -8, 4, double.PositiveInfinity}).Concat(prices).ToArray();
        var expected = Reference18(series,n);
        var actual = sine.Execute(series);
        for (int i = 0; i < actual.Count; i++) Near(actual[i],expected[i]);
        var straight = sine.Execute(ramp);
        for (int i = n - 1; i < ramp.Length; i++) Near(straight[i], ramp[i] - (n - 1) * 0.5);
    }
    sine.MaPeriod = int.MaxValue;
    Check(sine.Execute(prices).SequenceEqual(prices), "SineWMA period longer than data");
}

static double[] Reference11(double[] data, int length, double lambda)
{
    // Use the three direct coefficients with decimal arithmetic.
    int n = Math.Max(1, length);
    decimal l = (decimal)lambda, a = 2m / (n + 1m);
    var result = new double[data.Length];
    decimal prev = 0, prior = 0;
    int count = 0;
    for (int i = 0; i < data.Length; i++)
    {
        if (!double.IsFinite(data[i]))
        {
            result[i] = double.NaN;
            count = 0;
            continue;
        }
        decimal x = (decimal)data[i];
        decimal value = count < Math.Max(4, n) ? x :
            (a * x + (1 + 2 * l - a) * prev - l * prior) / (1 + l);
        prior = prev;
        prev = value;
        result[i] = (double)value;
        count++;
    }
    return result;
}

{
    var rema = new AllAverages { MAType = 11, MaPeriod = 3, MaParam1 = .5 };
    double[] jump11 = [50, 50, 50, 50, 59, 50, 50];
    var impulse = rema.Execute(jump11);
    Near(impulse[4], 53);
    Near(impulse[5], 53);
    Near(impulse[6], 52);
    var interrupted = prices.Take(70).Concat([double.NaN, double.PositiveInfinity])
        .Concat(prices).Concat([double.NegativeInfinity]).Concat(jump11).ToArray();
    foreach (int n in Enumerable.Range(1, 30).Concat([50, 100, 200, int.MaxValue]))
    foreach (double l in new[] { 0, .1, .5, .99, 1, 10 })
    {
        rema.MaPeriod = n;
        rema.MaParam1 = l;
        var line = rema.Execute(interrupted);
        var expected = Reference11(interrupted, n, l);
        for (int i = 0; i < line.Count; i++) Near(line[i], expected[i]);
        Check(line.Skip(72).Take(prices.Length).SequenceEqual(rema.Execute(prices)), "REMA restarts after gap");
        Check(rema.Execute(Enumerable.Repeat(50000.3, 500).ToArray()).All(y => y == 50000.3), "REMA constant");
        foreach (int size in new[] { 0, 1, 2, 4, 5, 14, 15, 16, 70, 71, 72, 73, 100, 399 })
            Check(line.Take(size).SequenceEqual(rema.Execute(interrupted[..size])), "REMA prefix");
    }
    rema.MaPeriod = 1;
    rema.MaParam1 = 0;
    Check(rema.Execute(prices).SequenceEqual(prices), "REMA identity at period one and lambda zero");
    rema.MaPeriod = 3;
    double m = double.MaxValue;
    Near(rema.Execute([m, m, m, m, -m])[4], 0);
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

if (args.Length != 0)
{
    var options = new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    var samples = JsonSerializer.Deserialize<Dictionary<string, double[]>>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(args[0])!, "samples.json")))!;
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    int count = 0, masked = 0, recovered = 0, bad = 0;
    double max = 0;
    foreach (var row in file.RootElement.EnumerateArray())
    {
        var key = row.GetProperty("key").GetString()!;
        block.MAType = row.GetProperty("mode").GetInt32();
        block.MaPeriod = row.GetProperty("n").GetInt32();
        block.MaPeriod2 = row.GetProperty("shift").GetInt32();
        block.MaParam1 = row.GetProperty("a").GetDouble();
        block.MaParam2 = row.GetProperty("b").GetDouble();
        var output = block.Execute(samples[key]);
        Check(output.Count == samples[key].Length, key);
        if (block.MAType == 22)
        {
            // The archive drops the first input and propagates missing data forever.
            var expected = Reference22(samples[key], block.MaPeriod);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        if (block.MAType == 21)
        {
            // The archive omits early changes and divides by zero after a flat window.
            var expected = Reference21(samples[key], block.MaPeriod, block.MaParam1);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        if (row.GetProperty("problem").ValueKind != JsonValueKind.Null) { recovered++; continue; }
        var original = row.GetProperty("r").Deserialize<double[]>(options)!;
        Check(original.Length == output.Count, key);
        if (block.MAType == 14 && (block.MaParam1 > 1 || block.MaParam1 is > 0 and < 0.01
            || samples[key].Any(v => !double.IsFinite(v))))
        {
            var expected = Reference14(samples[key], block.MaParam1);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        if (block.MAType == 11 && samples[key].Any(v => !double.IsFinite(v)))
        {
            var expected = Reference11(samples[key], block.MaPeriod, block.MaParam1);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        if (block.MAType == 15)
        {
            // The archive seeds with zero and can divide by a rounded zero.
            var expected = Reference15(samples[key], block.MaPeriod, block.MaParam1);
            for (int i = 0; i < output.Count; ++i)
                Check(output[i].Equals(expected[i]) || Math.Abs(output[i] - expected[i]) < 1e-8, $"NMA {key} {i}");
            continue;
        }
        if (block.MAType == 16 && (block.MaPeriod < 3 || samples[key].Any(v => !double.IsFinite(v))))
        {
            var expected = Reference16(samples[key], block.MaPeriod, block.MaParam1, block.MaParam2);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        if (block.MAType == 16 && output.Count > 0) Near(output[0], samples[key][0]);
        if (block.MAType == 17)
        {
            // The archive samples prices two bars late, including at period one.
            var expected = Reference17(samples[key], block.MaPeriod);
            for (int i = 0; i < output.Count; ++i)
                Check(output[i].Equals(expected[i]) || Math.Abs(output[i] - expected[i]) < 1e-8, $"QuickMA {key} {i}");
            continue;
        }
        if (block.MAType == 18)
        {
            // The archive omits the oldest weight and returns zero at n = 1.
            var expected = Reference18(samples[key], block.MaPeriod);
            for (int i = 0; i < output.Count; ++i)
                Check(output[i].Equals(expected[i]) || Math.Abs(output[i] - expected[i]) < 1e-8, $"SineWMA {key} {i}");
            continue;
        }
        if (block.MAType == 20)
        {
            // The archive seeds twice and never recovers from missing input.
            var expected = Reference20(samples[key], block.MaPeriod, block.MaParam1);
            for (int i = 0; i < output.Count; ++i)
                Check(output[i].Equals(expected[i]) || Math.Abs(output[i] - expected[i]) < 1e-8, $"T3 {key} {i}");
            continue;
        }
        if (block.MAType == 25)
        {
            // The archive uses a zero seed and an unbounded weight. Compare to the corrected definition.
            var expected = Reference25(samples[key], block.MaPeriod, block.MaParam1);
            for (int i = 0; i < output.Count; ++i) Near(output[i], expected[i]);
            continue;
        }
        int skip = block.MAType switch { 1 => block.MaPeriod2, 5 => block.MaPeriod, _ => 0 };
        bool reported = false;
        for (int i = 0; i < output.Count; ++i)
        {
            if (block.MAType == 16 && i == 0) continue; // Corrected first price checked above.
            if (i < skip) { Check(double.IsNaN(output[i]), "missing seed"); masked++; continue; }
            double diff = original[i].Equals(output[i]) ? 0 : Math.Abs(original[i] - output[i]);
            if (!(diff <= 1e-8))
            {
                if (!reported) Console.WriteLine($"{key} {block.MAType} n={block.MaPeriod} p={block.MaParam1} #{i}: {output[i]:R} vs {original[i]:R}");
                bad++;
                reported = true;
            }
            max = Math.Max(diff, max);
            count++;
        }
    }
    Console.WriteLine($"Original: {count} compared, {max:R} max, {bad} differences above 1e-8, {masked} unavailable, {recovered} error cases handled.");
    Check(count > 0 && bad == 0, "source comparison");
}
Console.WriteLine($"AllAverages: {checks} checks passed.");
