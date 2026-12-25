using System.Diagnostics;
using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    ++checks;
}
var block = new HullMA();
Check(block.Period == 10 && block.Speed == 2 && !block.Zerolag, "defaults");
Check(block.Execute(null!).Count == 0, "null");

IList<double> Run(double[] x, int n = 10, double s = 2, bool z = false)
{
    block.Period = n;
    block.Speed = s;
    block.Zerolag = z;
    return block.Execute(x);
}

// Independent reference: combine normalized triangular kernels by convolution.
// No call to the production averaging function or reuse of its start indices.
double[] Weights(int n) => Enumerable.Range(1, n).Select(i => 2.0 * i / n / (n + 1)).Reverse().ToArray();
double[] Combine(double[] a, double[] b)
{
    double[] k = new double[a.Length + b.Length - 1];
    for (int i = 0; i < a.Length; ++i)
        for (int j = 0; j < b.Length; ++j) k[i+j] += a[i] * b[j];
    return k;
}
double[] Difference(double[] a, double[] b) =>
    Enumerable.Range(0, Math.Max(a.Length,b.Length)).Select(i => 2 * a.ElementAtOrDefault(i) - b.ElementAtOrDefault(i)).ToArray();
double[] Kernel(int p, double s, bool z)
{
    var h = Combine(Difference(Weights(Convert.ToInt32(p / s)), Weights(p)), Weights(Convert.ToInt32(Math.Sqrt(p))));
    return z ? Difference(h, Combine(h, h)) : h;
}
double[] x = Enumerable.Range(0, 531).Select(i => Math.Sin(i * .271) * 70 + 50 + (i % 7) + (i == 39 ? 1000 : 0)).ToArray();
foreach (bool z in new[] { false, true })
{
    int first = z ? 23 : 12;
    foreach (int length in new[] { 0, 1, 3, 10, 11, first, first + 1, 55 })
    {
        var series = Run(Enumerable.Repeat(100d, length).ToArray(), z:z);
        Check(series.Count == length && series.Take(first).All(double.IsNaN)
              && series.Skip(first).All(v => v == 100), "short/constant");
    }
    var a = Enumerable.Range(1, 120).Select(i => (double)i).ToArray();
    var b = a.ToArray();
    b[10] = 1000;
    var left = Run(a, z:z);
    var right = Run(b, z:z);
    Check(left.Take(first).All(double.IsNaN) && left.Take(first).SequenceEqual(right.Take(first))
          && left[first] != right[first], "bar eleven must not change earlier readings");
    Check(Math.Abs(left[first] - (z ? 24 : 38.0 / 3)) < 1e-10, "linear ramp");
    foreach (int n in new[] { 1, 2, 3, 9, 10, 11, 50, 100, 200 })
    foreach (double s in new[] { .1, .5, 1, 2, 2.5, 5 })
    {
        var output = Run(x, n, s, z);
        int q = Convert.ToInt32(n / s);
        if (q < 1 || q >= x.Length) { Check(output.All(double.IsNaN), "unavailable"); continue; }
        var k = Kernel(n,s,z);
        Check(output.Take(k.Length).All(double.IsNaN), "no partial windows");
        for (int i = k.Length; i < x.Length; ++i)
        {
            double expected = k.Select((weight, j) => weight * x[i-j]).Sum();
            Check(Math.Abs(expected - output[i]) < 1e-10, $"convolution {i} {n} {s} {z}");
        }
        foreach (int end in new[] { 0, 1, 10, 11, 12, 13, 23, 24, 90, 201, 530 })
            Check(Run(x[..end], n,s,z).SequenceEqual(output.Take(end)), "prefix");
    }
    foreach (double bad in new[] { 0, -1, double.NaN, double.PositiveInfinity, double.Epsilon, 20, 33 })
        Check(Run(x, 10,bad,z).All(double.IsNaN), "invalid speed or window");
    foreach (int bad in new[] { -1, 0, int.MaxValue })
        Check(Run(x, bad,2,z).All(double.IsNaN), "invalid period");
    var gap = x.ToArray();
    gap[80] = double.NaN;
    var clean = Run(x, z:z);
    var dirty = Run(gap, z:z);
    Check(dirty.Skip(80).Take(first).All(double.IsNaN) && clean.Skip(80+first).SequenceEqual(dirty.Skip(80+first)), "finite gap");
    Check(Run(x,9,2,z).SequenceEqual(Run(x,9,2.25,z)), "4.5 rounds to four");
    Check(Run(x,11,2,z).SequenceEqual(Run(x,11,11.0/6,z)), "5.5 rounds to six");
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllText(args[0]));
    int exact = 0, unavailable = 0;
    foreach (var row in file.RootElement.EnumerateArray())
    {
        double[] input = row.GetProperty("src").Deserialize<double[]>()!;
        var actual = Run(input, row.GetProperty("p").GetInt32(), row.GetProperty("speed").GetDouble(), row.GetProperty("zerolag").GetBoolean());
        Check(actual.Count == input.Length, "length");
        for (int i = 0; i < actual.Count; i++)
        {
            if (double.IsNaN(actual[i])) { ++unavailable; continue; }
            Check(row.GetProperty("res")[i].GetDouble() == actual[i], "original value");
            ++exact;
        }
    }
    Check(exact > 0 && unavailable > 0, "coverage");
    Console.WriteLine($"{exact} exact legacy values, {unavailable} unavailable samples.");
}
Console.WriteLine($"{checks} checks passed.");
var prices = Enumerable.Range(0, 100001).Select(i => x[i % x.Length]).ToArray();
foreach (int n in new[] { 10, 50, 200 })
foreach (bool z in new[] {false,true})
foreach (var data in new[] { prices[..^1], prices })
{
    var times = new List<double>();
    var memory = new List<long>();
    for (int i = -4; i < 11; ++i)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        var output = Run(data,n,2,z);
        double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        GC.KeepAlive(output);
        if (i >= 0) { times.Add(ms); memory.Add(bytes); }
    }
    Console.WriteLine($"p={n}, z={z}, {data.Length} bars: {times.Order().ElementAt(5):F3} ms, {memory.Order().ElementAt(5)} B allocated (median of 11)");
}
