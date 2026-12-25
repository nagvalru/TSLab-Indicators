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
var block = new GeometricMean();
Check(block.Period == 15 && block.Execute(null!).Count == 0, "defaults");
IList<double> Run(double[] x, int n = 15)
{
    block.Period = n;
    return block.Execute(x);
}

bool Same(double x, double y) => x.Equals(y) || (double.IsFinite(x) && double.IsFinite(y) &&
    Math.Abs(x - y) <= Math.Max(Math.Abs(x), Math.Abs(y)) * 1e-12);
double Original(double[] x, int i, int p)
{
    if (i < p || p == 1) return x[i];
    double y = 1;
    for (int j = 0; j < p; j++) y *= Math.Pow(x[i-j], 1.0/p);
    return y;
}
Check(Run([]).Count == 0, "empty");
Check(Run([10, -1, 5], 0).All(double.IsNaN) && Run([8], -1).All(double.IsNaN), "invalid period");
Check(Run([3,5], int.MaxValue).SequenceEqual(new double[] {3,5}), "long period");
Check(Same(Run([100,4,9], 2)[2],6), "square root");
Check(Same(Run([2,4,8,16], 3)[3],8), "cube root");
Check(Same(Run([3,1e-300,1e300], 2)[2],1), "scale cancellation");
Check(Same(Run([3,double.MaxValue,double.MaxValue], 2)[2],double.MaxValue), "finite max");
Check(Run([3,double.Epsilon,double.Epsilon], 2)[2] == double.Epsilon, "subnormal");
var ramp = Enumerable.Range(1, 80).Select(i => (double)i).ToArray();
Check(Run(ramp).Take(15).SequenceEqual(ramp.Take(15)) && Same(Run(ramp)[15], 7.727540791374558), "first window");
var shock = Enumerable.Repeat(100d,70).ToArray();
foreach (var value in new[] {0d, -3d, double.NaN, double.PositiveInfinity, double.NegativeInfinity})
{
    shock[24] = value;
    var y = Run(shock);
    double expected = value == 0 ? 0 : double.IsInfinity(value) ? double.PositiveInfinity : double.NaN;
    Check(y.Skip(24).Take(15).All(x => Same(x,expected)) && Same(y[39],100), "special value leaves");
    Check(Run(shock,1).SequenceEqual(shock), "identity");
}
shock[24] = 0;
shock[25] = -3;
Check(double.IsNaN(Run(shock)[25]), "zero and negative");
var random = new Random(2025);
var mixed = Enumerable.Range(0, 1700).Select(i => random.NextDouble()*120+.002).ToArray();
var gap = mixed.ToArray();
for (int i = 12; i < gap.Length; i += 29) gap[i] = double.NaN;
Array.Fill(gap, 0, 57, 21);
var special = new[] { 1.0, 2, double.NegativeInfinity, 2, double.PositiveInfinity, 0, double.NaN, 1, -3, 5 };
foreach (var x in new[] { mixed, gap, ramp, shock, special, ramp.Reverse().ToArray(), Enumerable.Repeat(-1d,250).ToArray() })
foreach (int p in Enumerable.Range(1, 30).Concat(new[] { 50, 100, 200 }))
{
    var sample = x.ToArray();
    var y = Run(sample, p);
    Check(sample.SequenceEqual(x), "input unchanged");
    for (int i = 0; i < y.Count; ++i)
        Check(Same(y[i],Original(x,i,p)), $"reference {i}, period {p}, got {y[i]}, expected {Original(x,i,p)}");
    foreach (int length in new[] {0, 1, p - 1, p, p + 1, 37, 91, x.Length - 1})
        if (length <= x.Length) Check(Run(x[..length], p).SequenceEqual(y.Take(length)), "prefix");
}
var stable = Enumerable.Range(0,100000).Select(i => i%2 == 0 ? 1e-250 : 1e250).ToArray();
Check(Run(stable,200).Skip(200).All(y => Same(y,1)), "long history");
var mutated = ramp.ToArray();
var prior = Run(mutated);
mutated[25] = .01;
var after = Run(mutated);
Check(Enumerable.Range(0,80).All(i => Same(prior[i],after[i]) == (i<25 || i>=40)), "correction and recovery");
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
        if (p == 0)
        {
            Check(output.All(double.IsNaN), "zero");
            ++invalid;
            continue;
        }
        var old = row.GetProperty("res").Deserialize<double[]>(opt)!;
        for (int j=0; j<old.Length; j++) Check(Same(output[j],old[j]), $"original {p}, {j}");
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
