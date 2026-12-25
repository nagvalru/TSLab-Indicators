using System.Diagnostics;
using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
void Near(double a, double b, string name)
    => Check(a == b || (double.IsFinite(a) && double.IsFinite(b) &&
             Math.Abs(a - b) <= 1e-13 * Math.Abs(b) + 1e-18), $"{name}: {a:R} vs {b:R}");
IList<double> Run(double[] x, int p = 9, double o = 1, double s = 6)
    => new ALMA { ALMAperiod = p, Offset = o, Sigma = s }.Execute(x);

var block = new ALMA();
Check(block.ALMAperiod == 9 && block.Offset == 1 && block.Sigma == 6, "defaults");
Check(block.Execute(null!).Count == 0 && Run([]).Count == 0, "missing source");
foreach (int p in new[] { -1, 0, 3, 5, int.MaxValue })
    Check(Run([10, 11, 12], p).SequenceEqual(new double[3]), "invalid or not enough bars");
var ramp = Enumerable.Range(1, 10).Select(i => (double)i).ToArray();
Check(Run(ramp).Take(9).All(y => y == 0), "initial zeros");
Near(Run(ramp)[9], 9.090447733215623, "default center");
Near(Run(ramp, 9, .85)[9], 7.849209311476448, "floored center");
Near(Run(ramp, 9, .5)[9], 6, "symmetric window");
Near(Run(ramp, 9, 0)[9], 2.909552266784377, "oldest");
Check(Run(ramp,9,.80).SequenceEqual(Run(ramp,9,.85)), "same floored index");
Check(!Run(ramp,9,.85).SequenceEqual(Run(ramp,9,.90)), "new floored index");
Check(Run(ramp,9,1,1)[9] < Run(ramp)[9] && Run(ramp)[9] < Run(ramp,9,1,10)[9], "width");
Near(Run(ramp,9,0,0)[9],6,"zero sigma limit");
var values = Enumerable.Range(0, 255).Select(i => 100 + Math.Round(5*Math.Sin(i*.415)+i*.04+(i%7)*.09,2)).ToArray();
var reference = values.ToArray();
foreach (int p in new[] { 1, 3, 9, 10, 50, 100, 200 })
foreach (double s in new[] { 1.0, 6.0, 10.0 })
foreach (double o in new[] { 0.0, .35, .50, .85, 1.0 })
{
    var y = Run(values, p, o, s);
    var flat = Run(Enumerable.Repeat(50.0, values.Length).ToArray(), p, o, s);
    Check(y.Count == values.Length && y.Take(p).All(x => x == 0), "length and warmup");
    // Independent calculation from the newest bar backwards, normalizing only at the end.
    int peakAge = p - 1 - (int)Math.Floor(o * (p - 1));
    var kernel = Enumerable.Range(0,p).Select(age => Math.Exp(-.5*Math.Pow((age-peakAge)*s/p,2))).ToArray();
    double total = kernel.Sum();
    for (int i = p; i < values.Length; i++)
    {
        double dot = 0;
        for (int age = 0; age < p; age++) dot += kernel[age] * values[i-age];
        Near(y[i], dot / total, "Gaussian weights");
        Near(flat[i], 50, "flat");
    }
    foreach (int n in new[] { 1, p-1, p, p+1, 210, 253, 254 })
        Check(Run(values[..n], p, o, s).SequenceEqual(y.Take(n)), "unchanged prefix");
}
Check(reference.SequenceEqual(values), "source unchanged");
var gap = Run([1, 2, 3, double.NaN, 5, 6, 7], 3);
Check(gap.Skip(3).Take(3).All(double.IsNaN) && double.IsFinite(gap[6]), "gap leaves window");
var changed = values.ToArray();
changed[90] += 5;
var oldValues = Run(values);
var edited = Run(changed);
Check(Enumerable.Range(0, values.Length).Where(i => oldValues[i] != edited[i]).SequenceEqual(Enumerable.Range(90, 9)), "price correction");
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllText(args[0]));
    int valid = 0, shortRows = 0;
    foreach (var r in file.RootElement.EnumerateArray())
    {
        double[] x = r.GetProperty("src").Deserialize<double[]>()!;
        int p = r.GetProperty("p").GetInt32();
        var actual = Run(x, p, r.GetProperty("offset").GetDouble(), r.GetProperty("sigma").GetDouble());
        var expected = r.GetProperty("res").Deserialize<double[]>();
        if (expected is null)
        {
            Check(x.Length < p && actual.Count == x.Length && actual.All(v => v == 0), "safe short series");
            shortRows++;
            continue;
        }
        Check(actual.SequenceEqual(expected), $"exact original series {valid}");
        valid++;
    }
    Check(valid > 0 && shortRows > 0, "baseline coverage");
    Console.WriteLine($"{valid} reference series matched exactly, {shortRows} null results replaced with zero-filled series.");
}
Console.WriteLine($"{checks} checks passed.");

foreach (int n in new[] { 9, 50, 200 })
{
    block.ALMAperiod = n;
    var source = Enumerable.Range(0, 100001).Select(i => values[i%values.Length]).ToArray();
    foreach (var data in new[] { source[..^1], source })
    {
        var times = new List<double>();
        var memory = new List<long>();
        for (int i = -4; i < 11; ++i)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            var output = block.Execute(data);
            double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            GC.KeepAlive(output);
            if (i >= 0) { times.Add(ms); memory.Add(bytes); }
        }
        Console.WriteLine($"p={n}, {data.Length} bars: {times.Order().ElementAt(5):F3} ms, {memory.Order().ElementAt(5)} B allocated (median of 11)");
    }
}
