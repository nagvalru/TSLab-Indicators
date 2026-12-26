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
static bool Same(double x, double y) => x.Equals(y);

var block = new AMASlope();
Check((block.AMAPeriod, block.nfast, block.nslow) == (20, 2, 30), "defaults");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
try { block.Execute(null!); throw new Exception("null accepted"); }
catch (ArgumentNullException) { }
var linear = Enumerable.Range(0, 330).Select(i => 100.0 + i).ToArray();
for (int i = 1; i <= 22; i++)
    Check(block.Execute(linear[..i]).SequenceEqual(new double[i]), $"warm-up {i}");
var rise = block.Execute(linear);
double rate = 2.0 / 31 + 20 / (20 + 1e-9) * (2.0 / 3 - 2.0 / 31);
Check(rise[22] == 100 + rate * rate * 22 - 100, "initial jump");
Check(rise[23] > 0 && rise[23] < rise[22], "second update");
Check(block.Execute(linear.Reverse().ToArray()).Skip(22).All(x => x < 0), "negative");
Check(block.Execute(Enumerable.Repeat(18.5, 333).ToArray()).All(x => x == 0), "constant");
var gap = linear.ToArray();
gap[1] = double.NaN;
Check(block.Execute(gap).SequenceEqual(rise), "unused warm-up bar");
gap[25] = double.NaN;
Check(block.Execute(gap).Skip(25).All(double.IsNaN), "gap propagation");
var unchanged = Enumerable.Repeat(1e14, 23).ToArray();
unchanged[0] = Math.BitIncrement(unchanged[22]);
Check(block.Execute(unchanged)[22] == 0, "round before subtraction");
var random = new Random(52);
var src = Enumerable.Range(0, 511).Select(i => 100 + Math.Sin(i / 12.0) + random.NextDouble()).ToArray();
var copy = src.ToArray();
foreach (var (n, f, s) in new[] { (10,1,1), (10,3,3), (20,2,30), (50,1,50), (100,10,1) })
{
    var h = new AMASlope { AMAPeriod=n, nfast=f, nslow=s };
    var y = h.Execute(src);
    Check(y.Count == src.Length && src.SequenceEqual(copy), "length/input mutation");
    double avg = src[0];
    for (int i=n+2; i<src.Length; i++)
    {
        double path = 1e-9;
        for (int k=i-n; k<i; k++) path += Math.Abs(src[k+1]-src[k]);
        double er = Math.Abs(src[i] - src[i-n]) / path;
        double a = (1-er)*2/(s+1) + er*2/(f+1);
        double delta = (src[i] - avg) * a * a;
        Check(Math.Abs(y[i] - delta) <= 1e-11, $"reference {n} {i}");
        avg += delta;
    }
    for (int length = 0; length < src.Length; length++)
    {
        var prefix = h.Execute(src[..length]);
        Check(prefix.Count == length, "empty or short prefix");
        for (int i = 0; i < length; ++i)
            Check(Same(y[i], prefix[i]), $"prefix {n} {length} {i}");
    }
}
if (args.Length != 0)
{
    static double Value(JsonElement e) => e.ValueKind == JsonValueKind.String
        ? double.Parse(e.GetString()!, CultureInfo.InvariantCulture) : e.GetDouble();
    using var samples = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0]))!, "samples.json")));
    using var reference = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    int rows = 0, shortRows = 0, points = 0;
    foreach (var item in reference.RootElement.EnumerateArray())
    {
        string key = item.GetProperty("key").GetString()!;
        var input = samples.RootElement.GetProperty(key).EnumerateArray().Select(Value).ToArray();
        var test = new AMASlope { AMAPeriod=item.GetProperty("n").GetInt32(), nfast=item.GetProperty("f").GetInt32(), nslow=item.GetProperty("s").GetInt32() };
        var y = test.Execute(input);
        var expected = item.GetProperty("values");
        rows++;
        if (expected.ValueKind == JsonValueKind.Null)
        {
            Check(input.Length < test.AMAPeriod + 2 && y.Count == input.Length && y.All(x => x == 0), key);
            shortRows++;
            continue;
        }
        Check(expected.GetArrayLength() == y.Count, key);
        for (int i = 0; i < y.Count; i++)
        {
            Check(Same(y[i], Value(expected[i])), $"original {key}/{i}");
            points++;
        }
    }
    Console.WriteLine($"Original: {rows} runs, {shortRows} short, {points} exact values including NaN");
}
Console.WriteLine($"{checks} checks passed");
var data = Enumerable.Range(0, 100000).Select(i => 50000 + 4*Math.Sin(i / 10.0) + random.NextDouble()).ToArray();
foreach (int n in new[] { 10, 20, 50, 100 })
{
    block.AMAPeriod = n;
    for (int i=0; i<5; i++) block.Execute(data);
    var ms = new List<double>();
    var sizes = new List<long>();
    for (int i=0; i<11; i++)
    {
        long a = GC.GetAllocatedBytesForCurrentThread();
        long t = Stopwatch.GetTimestamp();
        var result = block.Execute(data);
        var elapsed = Stopwatch.GetElapsedTime(t);
        long b = GC.GetAllocatedBytesForCurrentThread();
        GC.KeepAlive(result);
        ms.Add(elapsed.TotalMilliseconds);
        sizes.Add(b-a);
    }
    Console.WriteLine($"100000 bars N={n}, median of 11: {ms.Order().ElementAt(5):F4} ms, {sizes.Order().ElementAt(5)} B/run");
}
