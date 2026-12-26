using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    checks++;
}

var api = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)api;
var h = new FlatOscillator();
Check(h.Period == 20 && typeof(FlatOscillator).GetProperties().Single(
    p => p.IsDefined(typeof(HandlerParameter))).Name == "Period", "Period");
try { h.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }

IDataBar Bar(double hi, double lo) =>
    new DataBar(new DateTime(2026, 1, 1), lo, hi, lo, hi, 1, 0);

double[] Evaluate(IDataBar[] bars, int period)
{
    feed.Bars = bars;
    h.Period = period;
    Check(h.Period == Math.Max(period, 1), "period bound");
    return h.Execute(api).ToArray();
}

void Test(IDataBar[] a, int n, string key, double[]? expected = null)
{
    var values = Evaluate(a, n);
    n = Math.Max(1, n);
    Check(a.Length == values.Length, key + " length");
    if (expected != null) Check(values.SequenceEqual(expected), key + " original");
    // Independently expand the range one bar at a time.
    for (int i = 0; i < a.Length; i++)
    {
        double upper = double.NegativeInfinity, lower = double.PositiveInfinity;
        double result = 0;
        if (i >= n)
        {
            for (int k = 1; k <= n; k++)
            {
                upper = Math.Max(upper, a[i - k].High);
                lower = Math.Min(lower, a[i - k].Low);
                if (upper < a[i].High || lower > a[i].Low) continue;
                result = (double)(n + 1 - k) * 100 / n;
                break;
            }
        }
        Check(values[i] is >= 0 and <= 100 && Math.Abs(values[i] - result) <= 1e-12, key + " range");
    }
    foreach (int len in new[] { 0, 1, n, n + 1, n * 2 - 1, n * 2, n * 2 + 1, a.Length - 1 })
        if (len >= 0 && len < a.Length)
            Check(values.Take(len).SequenceEqual(Evaluate(a[..len], n)), key + " prefix");
}

Test([], 20, "empty");
Test([Bar(1, 0)], int.MaxValue, "short");
Test([Bar(9, 5), Bar(12, 7), Bar(9, 3), Bar(11, 5), Bar(10, 5), Bar(11, 4)], 3, "split",
    [0, 0, 0, 100 - 100d / 3, 100, 100 - 200d / 3]);
Test([Bar(2, 0), Bar(2, 0), Bar(3, -1), Bar(4, -2)], 0, "clamp", [0, 100, 0, 0]);
var flat = Enumerable.Repeat(Bar(42, 42), 400).ToArray();
var rising = Enumerable.Range(0, 400).Select(i => Bar(i + 1, i)).ToArray();
var random = new Random(47);
var varied = Enumerable.Range(0, 2048).Select(i =>
{
    double lo = random.Next(-70, 50);
    return Bar(lo + (i % 71 == 0 ? 500 : random.Next(0, 130)), lo);
}).ToArray();
foreach (int n in new[] { -3, 1, 2, 3, 10, 15, 20, 50, 100, 200, 400, 2000 })
{
    Test(flat, n, "flat");
    Test(rising, n, "rising");
    Test(rising.Reverse().ToArray(), n, "falling");
    Test(varied, n, "varied");
    Test(varied.Reverse().ToArray(), n, "reversed");
}
Check(Evaluate(flat, 20).Skip(20).All(v => v == 100), "equal bounds");
Check(Evaluate(rising, 20).All(v => v == 0), "new highs");

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    int count = 0;
    foreach (var item in file.RootElement.EnumerateArray())
    {
        var a = item.GetProperty("data").EnumerateArray()
            .Select(t => Bar(t.GetProperty("h").GetDouble(), t.GetProperty("l").GetDouble())).ToArray();
        Test(a, item.GetProperty("period").GetInt32(), item.GetProperty("name").GetString()!,
             item.GetProperty("y").Deserialize<double[]>()!);
        count += a.Length;
    }
    Console.WriteLine($"Original: {file.RootElement.GetArrayLength()} sets, {count} points, exact.");
}
Console.WriteLine($"FlatOscillator: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
