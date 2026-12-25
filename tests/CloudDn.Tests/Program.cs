using System.Reflection;
using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

var block = new CloudDn();
int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}
double[] Run(double[] a, double[] b) =>
    block.Execute(a, b)?.ToArray() ?? throw new Exception("missing output");

// Select the candidate first, then mask bars where the condition is false.
double[] Expected(double[] a, double[] b)
{
    var y = new double[a.Length];
    for (int bar = 1; bar <= a.Length; bar += 2)
    {
        y[bar - 1] = b[bar - 1];
        if (bar < a.Length) y[bar] = a[bar];
    }
    for (int j = 0; j < y.Length; j++)
        if (double.IsNaN(a[j]) || double.IsNaN(b[j]) || a[j] >= b[j]) y[j] = 0;
    return y;
}

Check(!typeof(CloudDn).GetProperties().Any(p => p.IsDefined(typeof(HandlerParameter))), "parameterless");
Check(Run([], []).Length == 0, "empty");
Check(Run([8], [11]).Single() == 11, "one");
Check(Run([8,8,8,8], [11,11,11,11]).SequenceEqual([11d,8,11,8]), "flat inputs");
Check(Run([2,3,7,5], [1,4,0,9]).SequenceEqual([0d,3,0,5]), "no restart after gap");
Check(Run([0,-3,5,-2], [-3,-4,5,-1]).SequenceEqual([0d,0,0,-2]), "negative and equal");
Check(Run([double.NaN,3,5,7], [8,double.NaN,2,2]).SequenceEqual([0d,0,0,0]), "unordered");
Check(Run([double.PositiveInfinity, double.NegativeInfinity], [6,7]).SequenceEqual([0d,double.NegativeInfinity]), "infinity");
Check(block.Execute([1,2], [4]) == null && block.Execute([], [3]) == null, "different lengths");
Check(Run([7,7],[7,7]).SequenceEqual([0d,0]), "equality belongs to CloudUp");
Check(Run([0,2],[5,4]).SequenceEqual([5d,2]), "initial zero is an input");
var other = new CloudUp();
var rand = new Random(28);
var a = Enumerable.Range(0, 512).Select(i => i % 9 == 0 ? 0d : rand.NextDouble()*200-100).ToArray();
var b = a.Select((v,i) => i % 13 == 0 ? v : rand.NextDouble()*200-100).ToArray();
var reference = Expected(a, b);
var complement = other.Execute(a, b)!;
for (int i = 0; i < a.Length; ++i)
{
    Check(reference[i] + complement[i] == (i % 2 == 0 ? b[i] : a[i]), "pair covers every finite bar");
    Check(reference[i] == 0 || complement[i] == 0, "disjoint conditions");
}
for (int n = 0; n <= a.Length; n++)
{
    double[] x = a[..n], y = b[..n];
    double[] actual = Run(x, y);
    Check(x.SequenceEqual(a.Take(n)) && y.SequenceEqual(b.Take(n)), "unchanged inputs");
    Check(actual.SequenceEqual(reference.Take(n)), "closed bars");
    Check(Run(y,x).SequenceEqual(Expected(y,x)), "order matters");
    if (n == 0) continue;
    x[^1] = 200;
    y[^1] = 250;
    var revised = Run(x,y);
    Check(revised.Take(n-1).SequenceEqual(actual.Take(n-1)), "revision confined to last bar");
    Check(revised[^1] == (n % 2 == 0 ? 200 : 250), "last bar");
}
for (int start = 0; start < a.Length; start++)
{
    var v = Run(a[start..],b[start..]);
    Check(v.SequenceEqual(Expected(a[start..],b[start..])), "moving left edge");
    if (start % 2 == 0)
        Check(v.SequenceEqual(reference.Skip(start)), "same parity");
    else
        Check(v.Select((x,i) => x + reference[i+start]).SequenceEqual(
            a.Skip(start).Zip(b.Skip(start), (x,y) => x<y ? x+y : 0)), "reversed parity");
}
if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    foreach (var s in samples)
    {
        var actual = block.Execute(s.A, s.B);
        Check(s.Y == null ? actual == null : actual != null && actual.SequenceEqual(s.Y), s.Key);
    }
    Console.WriteLine($"{samples.Length} original cases, {samples.Sum(s => s.Y?.Length ?? 0)} exact values");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, double[] A, double[] B, double[]? Y);
