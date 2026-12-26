using System.Reflection;
using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}

var block = new AMkA();
Check(block.PeriodAMA == 9 && block.NFast == 2 && block.NSlow == 30 && block.Pow == 2, "defaults");
Check(typeof(AMkA).GetProperties().Where(p => p.IsDefined(typeof(HandlerParameter)))
    .Select(p => p.Name).Order().SequenceEqual(["NFast", "NSlow", "PeriodAMA", "Pow"]), "four effective inputs");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");

double[] path = Enumerable.Range(0, 256).Select(i => 60 + i * .07 + 8 * Math.Sin(i * .15)).ToArray();
double[] simple = Enumerable.Range(10, 12).Select(i => (double)i).ToArray();
Check(block.Execute(simple).Take(11).SequenceEqual(simple.Take(11)), "first eleven");
Check(Math.Abs(block.Execute(simple)[11] - 20.444444444355238) < 1e-13, "twelfth");
var kama = new KaufmanAdaptiveAverage { EfficiencyPeriod = 9 };
Check(kama.Execute(simple)[9] != block.Execute(simple)[9], "distinct from KAMA");

// Compare against a direct forward sum on a bounded series, independent of
// the production loop that traverses the changes in reverse order.
foreach (int p in new[] { 2, 9, 20 })
foreach (double power in new[] { 1, 1.5, 2, 3.5, 5 })
foreach (var (fast,slow) in new[] { (2d,30d), (2.5,17.5), (5d,5d), (20d,5d) })
{
    var h = new AMkA { PeriodAMA = p, Pow = power, NFast = fast, NSlow = slow };
    var y = h.Execute(path);
    double previous = path[p + 1];
    for (int i = p + 2; i < path.Length; ++i)
    {
        double sum = Enumerable.Range(i - p, p).Sum(j => Math.Abs(path[j + 1] - path[j]));
        double er = Math.Abs(path[i] - path[i - p]) / (sum + 1e-9);
        double factor = er * 2 / (fast + 1) + (1 - er) * 2 / (slow + 1);
        previous += (path[i] - previous) * Math.Pow(factor, power);
        Check(Math.Abs(y[i] - previous) < 2e-12, "independent calculation");
    }
    for (int n = 0; n <= path.Length; n++)
    {
        double[] x = path[..n];
        var actual = h.Execute(x);
        Check(actual.Count == n && actual.SequenceEqual(y.Take(n)), "unchanged prefix");
        Check(x.SequenceEqual(path.Take(n)), "input mutation");
        Check(actual.Take(p + 2).SequenceEqual(x.Take(p + 2)), "initial values");
        if (n == 0) continue;
        x[^1] += 12;
        var revised = h.Execute(x);
        Check(revised.Take(n - 1).SequenceEqual(y.Take(n - 1)), "revision confined to last bar");
        // Changing the last value also changes efficiency, so the response
        // need not be monotone in that value.
        double expected = x[^1];
        if (n > p + 2)
        {
            double total = Enumerable.Range(n - p, p).Sum(j => Math.Abs(x[j] - x[j - 1]));
            double er = Math.Abs(x[^1] - x[n - p - 1]) / (total + 1e-9);
            double gain = Math.Pow(er * 2 / (fast + 1) + (1 - er) * 2 / (slow + 1), power);
            expected = y[n - 2] + gain * (x[^1] - y[n - 2]);
        }
        Check(Math.Abs(revised[^1] - expected) < 2e-12, "revised current bar");
    }
    var constant = Enumerable.Repeat(-8.5, 400).ToArray();
    Check(h.Execute(constant).SequenceEqual(constant), "flat");
}
foreach (var invalid in new AMkA[] { new() { PeriodAMA=1 }, new() { PeriodAMA=21 }, new() { NFast=double.NaN },
    new() { NSlow=double.PositiveInfinity }, new() { Pow=.5 }, new() { Pow=5.1 } })
{
    try { invalid.Execute(simple); Check(false, "invalid setting accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Check(double.IsNaN(block.Execute([.. simple, double.NaN, 20d])[^1]), "NaN after smoothing starts");
if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    int shortRows = 0, points = 0;
    foreach (var s in samples)
    {
        var h = new AMkA { PeriodAMA=s.Period, NFast=s.Fast, NSlow=s.Slow, Pow=s.Pow };
        var y = h.Execute(s.X);
        if (s.Y == null)
        {
            Check(s.Error == "ArgumentOutOfRangeException" && s.X.Length > 0 && s.X.Length < s.Period + 2, s.Key);
            Check(y.SequenceEqual(s.X), "truncated warmup");
            shortRows++;
            continue;
        }
        Check(y.SequenceEqual(s.Y), s.Key);
        points += y.Count;
    }
    Console.WriteLine($"{samples.Length} original cases, {points} exact values, {shortRows} short histories repaired");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, int Period, double Fast, double Slow, double Pow, double[] X, double[]? Y, string? Error);
