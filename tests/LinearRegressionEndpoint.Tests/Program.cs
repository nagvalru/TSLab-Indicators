using System.Diagnostics;
using TSLab.Script.Handlers;
using End = TSLabIndicators.LinearRegressionEndpoint.LinearRegressionEndpoint;
using Line = TSLabIndicators.KaufmanLinearRegressionLine.KaufmanLinearRegressionLine;

int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    checks++;
    if (!ok) throw new Exception(why);
}

// Direct endpoint weights from the least-squares normal equations, without a slope,
// running sums or periodic rebuilds. Positions are numbered 0..n-1.
double Reference(double[] y, int t, int n)
{
    if (t < n - 1) return y[t];
    decimal weighted = 0;
    for (int j = 0; j < n; j++)
    {
        double value = y[t - n + 1 + j];
        if (!double.IsFinite(value)) return double.NaN;
        weighted += 2 * (3 * j - n + 2) * (decimal)value;
    }
    return (double)(weighted / (n * (n + 1)));
}

var block = new End();
Check(block.Period == 14, "default");
Check(typeof(End).GetProperties().Single(p => p.IsDefined(typeof(HandlerParameter), false)).Name == "Period", "interface");
Check(block.Execute([]).Count == 0, "empty");
try { block.Execute(null!); throw new Exception("null should fail"); }
catch (ArgumentNullException) { checks++; }

void Verify(double[] input, int period)
{
    block.Period = period;
    double[] original = (double[])input.Clone();
    var series = block.Execute(input);
    Check(series.Count == input.Length && input.SequenceEqual(original), "input or size");
    Check(series.SequenceEqual(new Line { _period = period }.Execute(input)), "Kaufman offset zero");
    for (int i = 0; i < input.Length; i++)
    {
        double expected = Reference(input, i, Math.Max(2, period));
        if (i < period - 1 || !double.IsFinite(expected))
            Check(expected.Equals(series[i]), "warm-up or missing value");
        else
        {
            double error = Math.Abs(series[i] - expected);
            maxError = Math.Max(maxError, error);
            Check(error < 1e-8, $"period {period} bar {i}: expected {expected:R}, got {series[i]:R}");
        }
    }
    // Include each initial window, its first shift, and subsequent rebuilds.
    for (int t = 0; t <= Math.Min(2 * period + 3, input.Length); t++)
        Check(block.Execute(input[..t]).SequenceEqual(series.Take(t)), "revised history");
}

double[] sample = [10,12,14,13,9,10,12,15,12,13,10,8];
Verify(sample, 3);
Check(block.Execute(sample).Take(4).SequenceEqual(new double[] {10,12,14,13.5}), "worked example");
Verify(sample, 14);
Verify(sample, 1);
Verify([0,0,500,500,500,10,-10,-20,0], 4);
Verify([double.NegativeInfinity,0,1,2,3,double.NaN,7,9,8,2,double.PositiveInfinity,5,8,9,10], 3);
var random = new Random(704);
var prices = Enumerable.Range(0, 1640).Select(i => 44000 + random.Next(-90000,90001)/100d).ToArray();
foreach (int n in new[] {2,3,14,50,100,200,499,500})
{
    Verify(Enumerable.Repeat(18.5, 2*n+2).ToArray(), n);
    Verify(prices, n);
    var high = Enumerable.Range(0, 1640).Select(i => 1e12 + .125*i).ToArray();
    Check(block.Execute(high).SequenceEqual(high), "large base with small increments");
    var before = block.Execute(prices);
    var edited = (double[])prices.Clone();
    edited[600] += 3;
    var after = block.Execute(edited);
    Check(before.Take(600).SequenceEqual(after.Take(600)), "past before correction");
    Check(Math.Abs(after[600] - before[600] - 6d*(2*n-1)/(n*(n+1))) < 1e-8, "weight of newest bar");
    Check(before.Skip(600+n).Zip(after.Skip(600+n)).All(p => Math.Abs(p.First-p.Second)<1e-8), "correction left window");
    Check(block.Execute(prices).SequenceEqual(before), "state from other input");
}
Console.WriteLine($"{checks} checks passed, max absolute error vs decimal endpoint weights {maxError:G6}");

// This stream handler receives the whole history on both calls. No incremental API.
foreach (int n in new[] {14,100,500})
foreach (int length in new[] {100000,100001})
{
    var input = Enumerable.Range(0,length).Select(i => prices[i%prices.Length]).ToArray();
    block.Period = n;
    for (int i = 0; i < 8; i++) GC.KeepAlive(block.Execute(input));
    var times = new double[41];
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < times.Length; i++)
    {
        long start = Stopwatch.GetTimestamp();
        var result = block.Execute(input);
        times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        GC.KeepAlive(result);
    }
    bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / times.Length;
    Array.Sort(times);
    Console.WriteLine($"{length} bars n={n}, full stream, median of 41: {times[20]:F4} ms, {bytes} B/run");
}
