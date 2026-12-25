using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, Stub>();
var feed = (Stub)(object)source;
var block = new Chinkou();
int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}
IList<double> Run(int shift, IList<double> prices)
{
    feed.Prices = prices;
    block.KijunPeriod = shift;
    return block.Execute(source);
}

// Assign each close to its destination as the data arrives.
double[] Expected(int shift, IList<double> prices)
{
    var expected = new double[prices.Count];
    for (int time = shift; time < prices.Count; time++)
        expected[time - shift] = prices[time];
    return expected;
}

Check(block.KijunPeriod == 26, "default shift");
Check(typeof(Chinkou).GetProperties().Single(p => p.IsDefined(typeof(HandlerParameter))).Name == "KijunPeriod", "only one parameter");
Check(block.Execute(null!).Count == 0 && block.Execute(source).Count == 0, "empty");
Check(Run(26, Enumerable.Range(100, 26).Select(n => (double)n).ToArray()).All(x => x == 0), "exact length");
Check(Run(26, Enumerable.Range(100, 27).Select(n => (double)n).ToArray()).SequenceEqual(new double[] {126}.Concat(new double[26])), "first point at bar 27");
Check(Run(5, new double[] {3,4,5,6,7,0,-1,double.NaN,9}).SequenceEqual(new double[] {0,-1,double.NaN,9,0,0,0,0,0}), "zero, negative and missing");
Check(Run(int.MaxValue, new double[] {1}).Single() == 0, "no overflow");
foreach (int p in new[] {0, -1, int.MinValue})
{
    try { Run(p, new double[] {1}); throw new Exception("invalid shift"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
var random = new Random(24);
double[] prices = Enumerable.Range(0, 420).Select(i => i switch
{
    < 60 => 100d,
    60 => 300d,
    61 => 0d,
    _ => random.NextDouble() * 200 - 100
}).ToArray();
foreach (int p in Enumerable.Range(1, 52))
{
    IList<double> prior = Array.Empty<double>();
    for (int n = 0; n <= prices.Length; n++)
    {
        double[] input = prices[..n];
        var y = Run(p, input);
        Check(y.SequenceEqual(Expected(p, input)), "stream vs bar-by-bar");
        Check(y.SequenceEqual(Run(p, Array.AsReadOnly(input))), "generic list fallback");
        Check(input.SequenceEqual(prices.Take(n)), "input unchanged");
        if (n > p)
        {
            int target = n - p - 1;
            Check(prior[target] == 0 && y[target] == prices[n - 1], "backfill");
            Check(prior.Take(target).SequenceEqual(y.Take(target)), "known prices stable");
            input[^1] += 1;
            var revised = Run(p, input);
            Check(revised[target] == y[target] + 1 && revised.Take(target).SequenceEqual(y.Take(target)), "open bar");
            Check(revised.Skip(target + 1).All(x => x == 0), "trailing zeros");
        }
        prior = y;
    }
}

if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    foreach (var s in samples)
        Check(Run(s.P, s.Bars.Select(b => b[3]).ToArray()).SequenceEqual(s.Y), s.Key);
    Console.WriteLine($"{samples.Length} original cases, {samples.Sum(s => s.Y.Length)} exact values");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, int P, double[][] Bars, double[] Y);
public class Stub : DispatchProxy
{
    public IList<double> Prices = Array.Empty<double>();
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_ClosePrices" ? Prices : throw new NotSupportedException(m?.Name);
}
