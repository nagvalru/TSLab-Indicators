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

double[] Run(CandleAverage block, double[] x)
{
    var stub = DispatchProxy.Create<ISecurity, HighSource>();
    ((HighSource)(object)stub).Set(x);
    return block.Execute(stub).ToArray();
}

static double[] Reference(double[] x, CandleAverage block)
{
    // Use the installed EMA and recompute each mean from scratch.
    if (x.Length == 0) return [];
    IList<double> Avg(int n) => new EMA { Period = n }.Execute(x);
    var a = Avg(block.C_period);
    var b = Avg(block.H_period);
    var d = Avg(block.L_period);
    var votes = new int[x.Length];
    var result = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        double left = b[i] - a[i], right = a[i] - d[i];
        votes[i] = left < right ? 1 : left > right ? -1 : 0;
        int from = Math.Max(0, i - block.Length + 1);
        result[i] = votes[from..(i + 1)].Average();
    }
    return result;
}

void Equal(IList<double> actual, IList<double> expected, string label, double eps = 0)
{
    Check(actual.Count == expected.Count, label + " length");
    for (int i = 0; i < actual.Count; i++)
    {
        Check(actual[i] is >= -1 and <= 1 && Math.Abs(actual[i] - expected[i]) <= eps,
            $"{label} bar {i}: {actual[i]:R} vs {expected[i]:R}");
    }
}

var handler = new CandleAverage();
Check((handler.C_period, handler.H_period, handler.L_period, handler.Length) == (9, 25, 27, 31), "defaults");
Check(typeof(CandleAverage).GetProperties().Count(p => p.IsDefined(typeof(HandlerParameter))) == 4, "parameters");
Equal(Run(handler, []), [], "empty");
Equal(Run(handler, [4]), [0], "single");
Equal(Run(handler, [10, 11, 10, 9, 10]), [0, .5, 2.0 / 3, .25, 0], "short");
Equal(Run(handler, [10, 10, 10, 10, 10, 10]), new double[6], "ties");
Equal(Run(handler, [1, 2, double.NaN, 2]), [0, .5, 1.0 / 3, .25], "unordered");
var rng = new Random(550);
var up = Enumerable.Range(1, 200).Select(i => (double)i).ToArray();
Check(Run(handler, up)[^1] == 1 && Run(handler, up.Reverse().ToArray())[^1] == -1, "trends");
var walk = Enumerable.Range(0, 555).Select(_ => rng.Next(-100, 101) * .25).ToArray();
var spike = Enumerable.Range(0, 155).Select(i => i == 42 ? 150d : 100d).ToArray();
var data = new[] { up, walk, spike, new double[84], new[] { 11d, 12, 14, 11, 0, 20 } };
foreach (var (c, h, l, n) in new[] {
    (9,25,27,31), (5,5,50,5), (50,5,5,50), (25,25,25,31), (5,50,50,5),
    (10,25,27,31), (9,26,27,31), (9,25,28,31), (9,25,27,32), (9,27,25,31) })
{
    (handler.C_period, handler.H_period, handler.L_period, handler.Length) = (c, h, l, n);
    foreach (var x in data)
    {
        var all = Run(handler, x);
        Equal(all, Reference(x, handler), $"{c}/{h}/{l}/{n}");
        foreach (var k in new[] { 0, 1, n - 1, n, n + 1, x.Length - 1 }.Where(k => k < x.Length))
            Equal(Run(handler, x[..k]), all[..k], "prefix");
        if (c == h && h == l) Equal(all, new double[x.Length], "same period");
    }
}
foreach (var file in args)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
    var high = doc.RootElement.GetProperty("high").EnumerateArray().Select(i => i.GetDouble()).ToArray();
    var source = doc.RootElement.GetProperty("original").EnumerateArray().Select(i => i.GetDouble()).ToArray();
    var block = new CandleAverage();
    Equal(Run(block, high), source, "original", 1e-10);
    Equal(Run(block, high), Reference(high, block), "built-in EMA");
    Console.WriteLine($"Reference: {high.Length} points");
}
Console.WriteLine($"CandleAverage: {checks} checks passed.");

public class HighSource : DispatchProxy
{
    private double[] _high = [];
    private IDataBar[] _bars = [];
    public void Set(double[] x)
    {
        _high = x;
        _bars = new IDataBar[x.Length];
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_HighPrices" => _high,
        "get_Bars" => _bars,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
