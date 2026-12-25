using System.Diagnostics;
using TSLab.Script.Handlers;
using Line = TSLabIndicators.KaufmanLinearRegressionLine.KaufmanLinearRegressionLine;
using End = TSLabIndicators.LinearRegressionEndpoint.LinearRegressionEndpoint;

int checks = 0;
double maxError = 0, endpointError = 0;
void Require(bool ok, string why)
{
    checks++;
    if (!ok) throw new Exception(why);
}

// Independent full fit in decimal, using positions 1..n instead of rolling moments.
double Reference(double[] y, int t, int n, int shift)
{
    if (t + 1 < n) return y[t];
    decimal sx = 0, sy = 0, xy = 0, xx = 0;
    for (int x = 1; x <= n; x++)
    {
        double v = y[t - n + x];
        if (!double.IsFinite(v)) return double.NaN;
        decimal z = (decimal)v;
        sx += x; sy += z; xy += x * z; xx += x * x;
    }
    decimal b = (n * xy - sx * sy) / (n * xx - sx * sx);
    return (double)((sy - b * sx) / n + b * (n + shift));
}

var line = new Line();
Require(line._period == 14 && line._forecastBar == 0, "defaults");
Require(typeof(Line).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter), false)) == 2, "interface");
Require(line.Execute([]).Count == 0, "empty");
try { line.Execute(null!); throw new Exception("null should fail"); }
catch (ArgumentNullException) { checks++; }

void Fit(double[] series, int n, int h)
{
    line._period = n; line._forecastBar = h;
    var result = line.Execute(series);
    Require(result.Count == series.Length, "length");
    var end = h == 0 ? new End { Period = n }.Execute(series) : null;
    for (int t = 0; t < series.Length; t++)
    {
        double expected = Reference(series, t, Math.Max(2, n), h);
        if (!double.IsFinite(expected))
        {
            Require(expected.Equals(result[t]), "missing data");
            continue;
        }
        double error = Math.Abs(result[t] - expected);
        maxError = Math.Max(error, maxError);
        Require(error <= 1e-8, $"n={n} h={h} t={t}: {result[t]:R} vs {expected:R} diff {error}");
        if (end != null)
        {
            var diff = Math.Abs(end[t] - result[t]);
            endpointError = Math.Max(endpointError, diff);
            Require(diff < 1e-7, $"endpoint {t} diff {diff}");
        }
    }
}

double[] sample = [10,12,14,13,9,10,12,15,12,13,10,8];
foreach (int shift in new[] { -1000, -5, -1, 0, 1, 5, 1000 })
{
    Fit([101], 14, shift);
    Fit(sample, 3, shift);
    Fit(sample, 1, shift);
    Fit(Enumerable.Repeat(18.5, 170).ToArray(), 50, shift);
    Fit([5,6,7,8,90,90,90,90,90,-12,100,100,100], 4, shift);
    Fit([2,4,6,double.NaN,7,3,11,3,double.PositiveInfinity,5,7,9,10], 3, shift);
    Fit([double.NegativeInfinity,0,1,1,0,1,2], 2, shift);
    Fit(Enumerable.Range(0, 5027).Select(i => (double)(i % 37 - 17)).ToArray(), 5000, shift);
}
line._period = 3; line._forecastBar = -1;
Require(line.Execute(sample).Take(4).SequenceEqual(new double[]{10,12,12,13}), "negative offset is not a lag");
line._forecastBar = 1;
Require(line.Execute(sample).Take(4).SequenceEqual(new double[]{10,12,16,14}), "positive offset");
var rand = new Random(601);
var price = Enumerable.Range(0, 1241).Select(i => 48000 + rand.Next(-60000,60000)/100d).ToArray();
foreach (int period in new[] {2,3,14,50,100,200})
foreach (int h in new[] {-1000,-10,-1,0,1,10,1000})
{
    Fit(price, period, h);
    var all = line.Execute(price);
    for (int count = 1; count <= 112; count++)
    {
        var prefix = line.Execute(price[..count]);
        for (int j = 0; j < count; j++) Require(prefix[j] == all[j], "revised history");
    }
}
// These inputs are exactly representable in binary. Converting them via decimal
// would round some 16-digit prices, so use the exact straight line as the oracle.
line._period = 100; line._forecastBar = 19;
var high = line.Execute(Enumerable.Range(0, 2000).Select(i => 1e12 + i * .125).ToArray());
for (int i = 0; i < high.Count; i++)
    Require(high[i] == 1e12 + .125 * (i < 99 ? i : i + 19), "large base with small increments");
Console.WriteLine($"{checks} checks passed, max absolute error vs decimal {maxError:G5}, vs endpoint {endpointError:G5}");

foreach (int period in new[] {14,100,5000})
foreach (int length in new[] {100000,100001})
{
    var input = Enumerable.Range(0, length).Select(i => price[i % price.Length]).ToArray();
    line._period = period; line._forecastBar = 10;
    for (int j = 0; j < 8; j++) GC.KeepAlive(line.Execute(input));
    var times = new double[41];
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    for (int j = 0; j < times.Length; j++)
    {
        long start = Stopwatch.GetTimestamp();
        var result = line.Execute(input);
        times[j] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        GC.KeepAlive(result);
    }
    bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / times.Length;
    Array.Sort(times);
    Console.WriteLine($"{length} bars n={period} h=10 full stream, median of 41: {times[20]:F4} ms, {bytes} B/run");
}
