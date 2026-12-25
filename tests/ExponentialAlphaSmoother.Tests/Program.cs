using System.Diagnostics;
using TSLab.Script.Handlers;

int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    checks++;
    if (!ok) throw new Exception(why);
}

var block = new ExponentialAlphaSmoother();
Check(typeof(ExponentialAlphaSmoother).FullName == "ExponentialAlphaSmoother", "saved type");
Check(typeof(ExponentialAlphaSmoother).GetProperties().Single(p =>
    p.IsDefined(typeof(HandlerParameter), false)).Name == "Alpha", "interface");
Check(block.Alpha == .30, "default");
Check(block.Execute(null!).Count == 0 && block.Execute([]).Count == 0, "empty input");
var example = block.Execute([10, 20, 20, 13]);
Check(example.Take(3).SequenceEqual(new[] {10d,13,15.1}) &&
    Math.Abs(example[3] - 14.47) <= Math.BitIncrement(14.47) - 14.47, "default example within one ULP");

// Independent weighted sum of all observations. The first input gets the
// remaining weight because it initializes the series, with no preceding level.
decimal Weighted(double[] x, int t, decimal alpha)
{
    decimal remaining = 1, total = 0;
    for (int j = t; j > 0; j--)
    {
        total += alpha * remaining * (decimal)x[j];
        remaining *= 1-alpha;
    }
    return total + remaining * (decimal)x[0];
}

void Compare(double[] x, double alpha, decimal expectedAlpha)
{
    var copy = x.ToArray();
    block.Alpha = alpha;
    var y = block.Execute(x);
    Check(y.Count == x.Length && copy.SequenceEqual(x), "length or input mutation");
    for (int t = 0; t < x.Length; t++)
    {
        double expected = (double)Weighted(x,t,expectedAlpha);
        double error = Math.Abs(y[t] - expected);
        maxError = Math.Max(maxError, error);
        Check(error < 1e-8, $"weighted reference at {t}, alpha={alpha}: {error}");
        if (t<35 || t%31==0)
            Check(block.Execute(x[..(t+1)]).SequenceEqual(y.Take(t+1)), "changed closed bar");
    }
}
double[] shortSeries = [10,12,14,13,9,10,12,15,12,13,10,8];
var rng = new Random(800);
var prices = Enumerable.Range(0,512).Select(i => 44000+rng.Next(-90000,90001)/100d).ToArray();
foreach (decimal a in new[] {.01m,.02m,.04m,.08m,.10m,.3m,.5m,.99m,1m})
{
    Compare([3],(double)a,a);
    Compare(Enumerable.Repeat(18.5, 50).ToArray(),(double)a,a);
    Compare([0,0,500,500,500,10,-10,-20,0],(double)a,a);
    Compare(shortSeries,(double)a,a);
    Compare(prices,(double)a,a);
}
foreach (double a in new[] {double.NaN,double.NegativeInfinity,double.PositiveInfinity})
    Compare(shortSeries,a,.30m);
Compare(shortSeries,1.1,1m);
Compare(shortSeries,-.1,0m);
Compare(shortSeries,0,0m);
block.Alpha = .5;
Check(block.Execute(shortSeries).Take(4).SequenceEqual(new[]{10d,11,12.5,12.75}), "EMA(3)");
Check(block.Execute([1, double.NaN, 2, 3]).Skip(1).All(double.IsNaN), "gap");
Check(block.Execute([double.MaxValue,-double.MaxValue])[1] == 0, "finite mean despite overflow");
block.Alpha = 1;
double[] extremes = [1e20, 1, double.MaxValue,-double.MaxValue,double.NaN,7];
var exact = block.Execute(extremes);
Check(exact.SequenceEqual(extremes) && !ReferenceEquals(exact,extremes), "unit weight");
block.Alpha = .3;
var baseline = block.Execute(prices);
var changed = prices.ToArray();
changed[^1] += 10;
var updated = block.Execute(changed);
Check(updated.SkipLast(1).SequenceEqual(baseline.SkipLast(1)) &&
    Math.Abs(updated[^1]-baseline[^1]-3)<1e-9, "open bar");
changed[^1] = prices[^1];
changed[140] += 10;
updated = block.Execute(changed);
Check(updated.Take(140).SequenceEqual(baseline.Take(140)), "pre-correction");
for (int j = 140; j < prices.Length; j++)
    Check(Math.Abs(updated[j]-baseline[j]-3*Math.Pow(.7,j-140)) < 1e-9, "decay after correction");
Check(block.Execute(prices).SequenceEqual(baseline), "state from prior execution");
Console.WriteLine($"{checks} checks passed, max absolute error vs explicit decimal weights {maxError:G6}");

// IStreamHandler is called with the full input on each run, including after appending one bar.
foreach (double a in new[] {.01,.30,1})
foreach (int length in new[] {100000,100001})
{
    var input = Enumerable.Range(0,length).Select(i => prices[i%prices.Length]).ToArray();
    block.Alpha = a;
    for (int i=0; i<10; i++) GC.KeepAlive(block.Execute(input));
    var times = new double[41];
    long bytes = GC.GetAllocatedBytesForCurrentThread();
    for (int i=0; i<times.Length; i++)
    {
        long start = Stopwatch.GetTimestamp();
        var result = block.Execute(input);
        times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        GC.KeepAlive(result);
    }
    bytes = (GC.GetAllocatedBytesForCurrentThread() - bytes) / times.Length;
    Array.Sort(times);
    Console.WriteLine($"{length} bars alpha={a}, full stream, median of 41: {times[20]:F4} ms, {bytes} B/run");
}
