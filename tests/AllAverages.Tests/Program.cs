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
Check(example.Execute(steady).All(v => v == 0), "NMA on flat input");
example.MAType = 16;
Check(example.Execute(ramp).Skip(1).Take(48).SequenceEqual(ramp.Skip(1).Take(48)), "NonLagMA seed");
example.MAType = 17;
var altered = prices.ToArray();
altered[^1] = -1;
altered[^2] = -2;
Check(example.Execute(altered)[^1] == example.Execute(prices)[^1], "QuickMA uses a delayed window");
example.MAType = 18;
Near(example.Execute(steady)[12], 100);
example.MAType = 19;
Near(example.Execute(steady)[22], 100);
example.MAType = 20;
Near(example.Execute(ramp)[2], 2 + Math.Pow(2.0 / 11, 3));
example.MAType = 21;
Check(example.Execute(steady).Skip(30).All(double.IsNaN), "VIDYA on zero CMO denominator");
example.MAType = 22;
Near(example.Execute(ramp)[10], 6.5);
Near(example.Execute(ramp)[11], 6.5 + (12 - 6.5) / 10);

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
        if (row.GetProperty("problem").ValueKind != JsonValueKind.Null) { recovered++; continue; }
        var original = row.GetProperty("r").Deserialize<double[]>(options)!;
        Check(original.Length == output.Count, key);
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
