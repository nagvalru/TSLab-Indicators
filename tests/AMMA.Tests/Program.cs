using System.Globalization;
using System.Text.Json;
using System.Diagnostics;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
void Check(bool ok, string issue)
{
    if (!ok) throw new Exception(issue);
    checks++;
}

var block = new AMMA();
Check(block.Period == 25, "default period");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
try { block.Execute(null!); throw new Exception("null accepted"); }
catch (ArgumentNullException) { }
Check(block.Execute(new double[]{ 73 }).SequenceEqual(new double[]{ 73 }), "one input");
Check(block.Execute(new double[]{ 78, 71 }).SequenceEqual(new double[]{ 78, 71 }), "two inputs");
var shortRun = block.Execute(new double[]{ 100, 125, 100, 100, 125 });
Check(shortRun.Count == 5 && shortRun.Zip(new double[]{ 100, 125, 124, 123.04, 123.1184 },
    (actual, rounded) => Math.Abs(actual - rounded)).Max() < 1e-12, "first updates");
Check(block.Execute(new double[]{ double.NaN, 125, 100 })[2] == 124, "first input not used after restart");
Check(double.IsNaN(block.Execute(new double[]{ 100, double.NaN, 0 })[2]), "gap in seed");
Check(double.IsNaN(block.Execute(new double[]{ 100, 102, double.NaN, 10 })[3]), "gap after seed");

var random = new Random(53);
double[] prices = Enumerable.Range(0, 2048).Select(i => 100 + i * 0.1 + random.NextDouble() * 5).ToArray();
double[] negative = prices.Select(p => -p).ToArray();
double[] original = prices.ToArray();
foreach (int n in Enumerable.Range(10, 41))
{
    block.Period = n;
    var y = block.Execute(prices);
    Check(y.Count == prices.Length, "length");
    Check(y[0] == prices[0] && y[1] == prices[1], "seed");
    var other = block.Execute(negative);
    var flat = block.Execute(Enumerable.Repeat(50d, 140).ToArray());
    Check(flat.All(v => v == 50), "constant");
    double reference = prices[1];
    for (int i = 2; i < prices.Length; i++)
    {
        reference += (prices[i] - reference) / n;
        Check(Math.Abs(reference - y[i]) < 1e-10, "independent recurrence");
        Check(other[i] == -y[i], "independent inputs");
    }
    foreach (int length in new[]{ 0, 1, 2, 3, n - 1, n, n + 1, 250, 1024, 2047 })
        Check(block.Execute(prices[..length]).SequenceEqual(y.Take(length)), "closed bars");
    Check(block.Execute(prices).SequenceEqual(y), "repeat");
    Check(prices.SequenceEqual(original), "source unchanged");
}

if (args.Length != 0)
{
    using var inputs = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "samples.json")));
    using var output = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    static double Number(JsonElement e) => e.ValueKind == JsonValueKind.String
        ? double.Parse(e.GetString()!, CultureInfo.InvariantCulture) : e.GetDouble();
    var samples = inputs.RootElement.EnumerateObject().ToDictionary(p => p.Name,
        p => p.Value.EnumerateArray().Select(Number).ToArray());
    int runs = 0, count = 0;
    foreach (var row in output.RootElement.EnumerateArray())
    {
        string key = row.GetProperty("key").GetString()!;
        block.Period = row.GetProperty("n").GetInt32();
        var result = block.Execute(samples[key]);
        var expected = row.GetProperty("y").EnumerateArray().Select(Number).ToArray();
        Check(result.SequenceEqual(expected), key);
        runs++;
        count += result.Count;
    }
    Check(runs == 533 && count == 94669, "incomplete reference");
    Console.WriteLine($"Original: {runs} runs, {count} exact values including NaN");
}
Console.WriteLine($"{checks} checks passed");
var x = Enumerable.Range(0, 100000).Select(i => 50000.0 + Math.Sin(i * 0.035)).ToArray();
foreach (int n in new[]{ 10, 25, 50 })
{
    block.Period = n;
    for (int i = 0; i < 10; i++) block.Execute(x);
    long[] bytes = new long[21];
    double[] ms = new double[21];
    for (int i = 0; i < ms.Length; i++)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var start = Stopwatch.GetTimestamp();
        var y = block.Execute(x);
        ms[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        bytes[i] = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(y);
    }
    Console.WriteLine($"100000 bars N={n}, median of 21: {ms.Order().ElementAt(10):F4} ms, {bytes.Order().ElementAt(10)} B/run");
}
