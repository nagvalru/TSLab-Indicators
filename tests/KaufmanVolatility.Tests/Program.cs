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
    => Check(a == b || (double.IsNaN(a) && double.IsNaN(b)) ||
             (double.IsFinite(a) && double.IsFinite(b) && Math.Abs(a - b) <= 1e-13 * Math.Abs(b) + 1e-22),
             $"{name}: {a:R} vs {b:R}");
IList<double> Run(double[] x, int period = 10, int smooth = 0)
    => new KaufmanVolatility { ERperiod = period, smooth = smooth }.Execute(x);

var block = new KaufmanVolatility();
Check(block.ERperiod == 10 && block.smooth == 0, "defaults");
Check(block.Execute(null!).Count == 0, "null");
Check(Run([], 6, 10).Count == 0, "empty");
Check(Run([1, 2, 3], 6, 10).SequenceEqual(new double[3]), "short input with smoothing");
Check(Run([1, 3, 5, 6], int.MaxValue, int.MaxValue).All(x => x == 0), "huge periods");
Check(Run([100, 1, 4, 3, 6], 3).SequenceEqual(new double[] { 0, 0, 0, 0, 7 }), "first complete sum skips the first change");
Check(Run([1, 3, 3, 3, 8, 8, 8, 8], 3).SequenceEqual(new double[] { 0, 0, 0, 0, 5, 5, 5, 0 }), "jump enters and leaves");
Check(Run([0, 1e17, 0, 1, 0], 2)[4] == 2, "large change drops out");
Near(Run([1, 0, 1e-12, 0], 2)[3], 2e-12, "tiny changes");
foreach (int p in new[] {1, 5, 10, 50, 60, 100, 200})
{
    foreach (var src in new[] {
        Enumerable.Range(0, 260).Select(i => (double)i).ToArray(),
        Enumerable.Range(0, 260).Select(i => 300.0 - i).ToArray(),
        Enumerable.Range(0, 260).Select(i => 100d + i%2).ToArray() })
    {
        var y = Run(src, p);
        Check(y.Take(p+1).All(v => v == 0) && y.Skip(p+1).All(v => v == p), $"unit moves {p}");
    }
    foreach (int smoothing in new[] { 0, 1, 10, 20 })
        Check(Run(Enumerable.Repeat(50.0, 500).ToArray(), p, smoothing).All(v => v == 0), "flat");
}
var values = Enumerable.Range(0, 250).Select(i => 100 + Math.Round(5*Math.Sin(i*.415)+i*.04+(i%7)*.09,2)).ToArray();
var reference = values.ToArray();
Check(Run(values, 0, -1).SequenceEqual(Run(values)), "legacy fallback");
foreach (int p in new[] {5, 10, 50, 100, 200})
{
    // Independent forward sum over a separate array of adjacent changes.
    var changes = values.Zip(values.Skip(1), (a,b) => Math.Abs(b-a)).ToArray();
    var y = Run(values, p);
    for (int i = p + 1; i < values.Length; i++)
        Near(y[i], changes.Skip(i-p).Take(p).Sum(), $"raw {p}/{i}");
}

// Test the fixed-phase filter against vvTSLtools.KaufmanVolty at start-up
// and after the internal volatility buffer fills.
foreach (var (n, expected) in new (int, double[])[] {
    (3, [11.996999147571067, 14.310655486891042, 13.793345925383793, 11.778429463918744, 15.565264341812421, 15.292777680575485, 12.603356925155458]),
    (20,[11.86, 14.289999999999992, 13.659999999999997, 13.209438628143731, 14.227096839766068, 13.60889338198426, 12.560577713232755]) })
{
    var y = Run(values, 10, n);
    int[] bars = [65, 70, 79, 80, 130, 220, 249];
    for (int i = 0; i < bars.Length; i++) Near(y[bars[i]], expected[i], $"JMA {n}/{bars[i]}");
}
foreach (int n in Enumerable.Range(0, 21))
{
    var whole = Run(values, 10, n);
    for (int k = 1; k <= values.Length; ++k)
        Check(Run(values[..k], 10, n).SequenceEqual(whole.Take(k)), $"prefix {n}/{k}");
    var missing = values.ToArray();
    missing[90] = double.NaN;
    var z = Run(missing, 10, n);
    Check(z.Take(90).SequenceEqual(whole.Take(90)) && z.Skip(90).Take(11).All(double.IsNaN) &&
          z.Skip(101).All(double.IsFinite), "recovery");
}
Check(values.SequenceEqual(reference), "source unchanged");
block.smooth = 3;
var saved = block.Execute(values);
block.ERperiod = 50;
Check(block.Execute(values).SequenceEqual(Run(values, 50, 3)), "parameter change");
Check(block.Execute(values.Reverse().ToArray()).SequenceEqual(Run(values.Reverse().ToArray(), 50, 3)), "other series");
Check(saved.SequenceEqual(Run(values, 10, 3)), "old output unchanged");

// Optionally compare full series to a local JSON test fixture exported from another implementation.
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    int valid = 0, shortRows = 0;
    foreach (var row in file.RootElement.EnumerateArray())
    {
        if (row.TryGetProperty("error", out _)) { shortRows++; continue; }
        var actual = Run(row.GetProperty("src").Deserialize<double[]>()!,
                         row.GetProperty("p").GetInt32(), row.GetProperty("post").GetInt32());
        var expected = row.GetProperty("res").Deserialize<double[]>()!;
        Check(actual.Count == expected.Length, "length");
        for (int i = 0; i < actual.Count; i++) Near(actual[i], expected[i], $"row {valid} bar {i}");
        valid++;
    }
    Console.WriteLine($"{valid} reference series matched, {shortRows} unavailable in reference.");
}
Console.WriteLine($"{checks} checks passed.");

// A stream handler gets the entire series even when the caller adds one bar.
foreach (int n in new[] { 0, 5 })
{
    block.ERperiod = 50;
    block.smooth = n;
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
        Console.WriteLine($"p=50 smooth={n}, {data.Length} bars: {times.Order().ElementAt(5):F3} ms, {memory.Order().ElementAt(5)} B allocated (median of 11)");
    }
}
