using System.Text.Json;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}

double[] Run(LeManTrend block, double[] high, double[] low)
{
    var instrument = DispatchProxy.Create<ISecurity, TestSource>();
    ((TestSource)(object)instrument).Set(high, low);
    return block.Execute(instrument).ToArray();
}

void Equal(IList<double> actual, IList<double> expected)
{
    Check(actual.Count == expected.Count, "bar count");
    for (int i = 0; i < actual.Count; i++)
    {
        double x = actual[i], y = expected[i];
        if (!x.Equals(y) && !(Math.Abs(x - y) < 1e-8))
            throw new Exception($"bar {i}, expected {y:R}, got {x:R}");
        ++checks;
    }
}

var handler = new LeManTrend();
Check((handler.MinPeriod, handler.MiddlePeriod, handler.MaxPeriod, handler.Smooth, handler.Down)
      == (13, 21, 34, 3, false), "defaults");
try { handler.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
var rng = new Random(164);
var high = Enumerable.Range(0, 340).Select(i => 51420 + Math.Round(rng.NextDouble() * 20, 2)).ToArray();
var low = high.Select(x => x - rng.Next(4, 17)).ToArray();
var up = Enumerable.Range(0, 150).Select(i => i * 0.125).ToArray();
var pulse = new double[240];
pulse[55] = 100;
pulse[93] = -60;
var gapHigh = high.ToArray();
var gapLow = low.ToArray();
gapHigh[0] = gapHigh[41] = gapHigh[42] = gapLow[70] = double.NaN;
gapHigh[^1] = gapLow[160] = double.PositiveInfinity;
gapLow[161] = double.NegativeInfinity;
foreach (bool down in new[] { false, true })
{
    handler = new LeManTrend { Down = down };
    Check(Run(handler, [], []).Length == 0, "empty");
    foreach (int n in new[] { 1, 2, 4, 5, 6, 12, 13, 14, 20, 21, 22, 33, 34, 35, 50, 450 })
    {
        var flat = Enumerable.Repeat(50.0, n).ToArray();
        Equal(Run(handler, flat, flat), new double[n]);
    }
    var whole = Run(handler, high, low);
    for (int i = 1; i <= high.Length; i++)
        Check(Run(handler, high[..i], low[..i]).SequenceEqual(whole.Take(i)), "stable prefix");
    Check(Run(handler, high, low).SequenceEqual(whole), "stateless");
    var inverted = Run(new LeManTrend { Down = !down }, low.Select(x => -x).ToArray(), high.Select(x => -x).ToArray());
    Equal(inverted, whole);
    foreach (int p in Enumerable.Range(3, 8))
    {
        foreach (var (a,b,c) in new[] { (13,21,34), (5,5,5), (50,50,50), (50,5,21), (5,50,5), (34,13,21) })
        {
            handler = new LeManTrend { Down = down, Smooth = p, MinPeriod = a, MiddlePeriod = b, MaxPeriod = c };
            Verify(handler, high, low);
            Verify(handler, gapHigh, gapLow);
            Verify(handler, up, up);
            Verify(handler, pulse, pulse);
        }
    }
    for (int p = 5; p <= 50; p++)
        Verify(new LeManTrend { MinPeriod = p, MiddlePeriod = 55 - p, MaxPeriod = p, Down = down }, high, low);
    Equal(Run(new LeManTrend { MinPeriod = -1, MiddlePeriod = 54, Smooth = 2, Down = down }, high, low),
          Run(new LeManTrend { MinPeriod = 5, MiddlePeriod = 50, Smooth = 3, Down = down }, high, low));
}
Equal(Run(new LeManTrend(), up, up), new double[up.Length]);
Equal(Run(new LeManTrend { Down = true }, up.Reverse().ToArray(), up.Reverse().ToArray()), new double[up.Length]);

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    double[] Series(string key) => file.RootElement.GetProperty(key).EnumerateArray().Select(v => v.GetDouble()).ToArray();
    var h = Series("BarH");
    var l = Series("BarL");
    foreach (bool down in new[] { false, true })
    {
        foreach (int p in Enumerable.Range(3, 8))
            Verify(new LeManTrend { Down = down, Smooth = p }, h, l);
        Equal(Run(new LeManTrend { Down = down, Smooth = 5 }, h, l), Series(down ? "JsByLow" : "JsByHigh"));
    }
}
Console.WriteLine($"LeManTrend: {checks:N0} checks passed.");

void Verify(LeManTrend block, double[] h, double[] l)
{
    double[] x = block.Down ? l : h;
    var copy = x.ToArray();
    var y = Run(block, h, l);
    Check(copy.SequenceEqual(x), "input preserved");
    int start = 0;
    var raw = new double[x.Length];
    var windows = new[] { block.MinPeriod, block.MiddlePeriod, block.MaxPeriod };
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            start = i + 1;
            raw[i] = double.NaN;
            continue;
        }
        foreach (int n in windows)
        {
            var bars = x[Math.Max(start, i - n + 1)..(i + 1)];
            raw[i] += block.Down ? bars.Min() - x[i] : x[i] - bars.Max();
        }
    }
    // Independent cascade of EMAs instead of the velocity recurrence.
    double alpha = 2 / (2 + 0.45 * (block.Smooth - 1));
    double[] Ema(double[] input)
    {
        var output = new double[input.Length];
        for (int i = 0; i < input.Length; ++i)
            output[i] = i == 0 || !double.IsFinite(output[i-1])
                ? input[i] : alpha * input[i] + (1 - alpha) * output[i - 1];
        return output;
    }
    var first = Ema(raw);
    var dema = first.Zip(Ema(first), (a,b) => 2 * a - b).ToArray();
    Equal(y, Ema(Ema(dema)));
    if (block.Smooth >= 5) Equal(y, new JsMA { Length = block.Smooth }.Execute(raw));
}

public class TestSource : DispatchProxy
{
    private double[] _high = [], _low = [];
    private IDataBar[] _bars = [];

    public void Set(double[] high, double[] low)
    {
        _high = high;
        _low = low;
        _bars = new IDataBar[high.Length];
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        "get_Bars" => _bars,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
