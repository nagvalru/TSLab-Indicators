using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    ++checks;
}
var block = new MovingMedian();
Check(block.Period == 15 && block.Execute(null!).Count == 0, "defaults");
IList<double> Run(double[] x, int n = 15)
{
    block.Period = n;
    return block.Execute(x);
}

// Re-sort each complete slice independently, including bars with repeated prices.
double[] Reference(double[] x, int p)
{
    var y = x.ToArray();
    for (int i = p; i < x.Length; ++i)
    {
        var t = x[(i - p + 1)..(i + 1)].Order().ToArray();
        y[i] = p % 2 == 1 ? t[p/2] : (t[p/2-1] + t[p/2]) / 2;
    }
    return y;
}
Check(Run([]).Count == 0, "empty");
Check(Run([10, -1, 5], 0).All(double.IsNaN) && Run([8], -1).All(double.IsNaN), "invalid period");
Check(Run([3,5], int.MaxValue).SequenceEqual(new double[] {3,5}), "very long period");
Check(Run([9, 2, 15, 0, 7], 3).SequenceEqual(new double[] {9, 2, 15, 2, 7}), "odd");
Check(Run([1, 3, 10, 4], 2).SequenceEqual(new double[] {1, 3, 6.5, 7}), "even");
Check(Run([2, double.MaxValue, double.MaxValue], 2)[2] == double.MaxValue, "finite midpoint");
Check(Run([0, double.Epsilon, double.Epsilon], 2)[2] == double.Epsilon, "subnormal midpoint");
var ramp = Enumerable.Range(1, 80).Select(i => (double)i).ToArray();
Check(Run(ramp).Skip(13).Take(4).SequenceEqual(new double[] {14, 15, 9, 10}), "first median");
var shock = Enumerable.Repeat(100d, 70).ToArray();
shock[14] = 1000;
Check(Run(shock)[14] == 1000 && Run(shock)[15] == 100, "last raw bar");
shock[14] = 100;
shock[15] = 1000;
Check(Run(shock).All(v => v == 100), "first filtered bar");
Array.Fill(shock, 110, 20, 20);
Check(Run(shock)[25] == 100 && Run(shock)[26] == 110, "seven new closes plus a preceding spike");
shock[15] = 100;
Check(Run(shock)[26] == 100 && Run(shock)[27] == 110 && Run(shock)[47] == 100, "majority");
Check(Run(shock, 14)[26] == 105 && Run(shock, 14)[27] == 110, "equal split");
var random = new Random(1925);
var mixed = Enumerable.Range(0, 1500).Select(i => random.Next(-9, 10) + (i % 5 == 0 ? 0.125 : 0)).ToArray();
var gap = mixed.ToArray();
for (int i = 12; i < gap.Length; i += 29) gap[i] = double.NaN;
Array.Fill(gap, double.NaN, 57, 21);
var special = new[] { 1.0, 2, double.NegativeInfinity, 2, double.PositiveInfinity, double.NaN, 1, -3, 5 };
foreach (var x in new[] { mixed, gap, ramp, shock, special, ramp.Reverse().ToArray(), Enumerable.Repeat(-1d,250).ToArray() })
foreach (int p in Enumerable.Range(1, 30).Concat(new[] { 50, 100, 200 }))
{
    var sample = x.ToArray();
    var y = Run(sample, p);
    Check(sample.SequenceEqual(x), "input unchanged");
    var expected = Reference(x, p);
    for (int i = 0; i < y.Count; ++i)
        Check(y[i].Equals(expected[i]), $"sorted slice {i}, period {p}");
    foreach (int length in new[] {0, 1, p - 1, p, p + 1, 37, 91, x.Length - 1})
        if (length <= x.Length) Check(Run(x[..length], p).SequenceEqual(y.Take(length)), "prefix");
}
if (args.Length != 0)
{
    var opt = new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    using var file = JsonDocument.Parse(File.ReadAllText(args[0]));
    int good = 0, count = 0, invalid = 0;
    foreach (var row in file.RootElement.EnumerateArray())
    {
        var x = row.GetProperty("src").Deserialize<double[]>(opt)!;
        int p = row.GetProperty("p").GetInt32();
        var output = Run(x, p);
        Check(output.Count == x.Length, "length");
        if (row.TryGetProperty("error", out var error))
        {
            Check(p == 0 && error.GetString() == "ArgumentOutOfRangeException" && output.All(double.IsNaN), "zero");
            ++invalid;
            continue;
        }
        Check(output.SequenceEqual(row.GetProperty("res").Deserialize<double[]>(opt)!), "original");
        count += x.Length;
        ++good;
    }
    Check(good > 0 && invalid > 0, "coverage");
    Console.WriteLine($"{good} original arrays, {count} matched values, {invalid} invalid inputs handled.");
}
Console.WriteLine($"{checks} checks passed.");

var prices = Enumerable.Range(0, 100001).Select(i => mixed[i % mixed.Length]).ToArray();
foreach (int n in new[] { 15, 50, 100, 200 })
foreach (var data in new[] { prices[..^1], prices })
{
    var times = new List<double>();
    var memory = new List<long>();
    for (int i = -4; i < 11; ++i)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        var output = Run(data,n);
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(output);
        if (i >= 0) { times.Add(ms); memory.Add(bytes); }
    }
    Console.WriteLine($"p={n}, {data.Length} bars: {times.Order().ElementAt(5):F3} ms, {memory.Order().ElementAt(5)} B allocated (median of 11)");
}
