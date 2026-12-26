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

double[] Run(EhlersLeading block, double[] high, double[] low)
{
    var instrument = DispatchProxy.Create<ISecurity, TestSource>();
    ((TestSource)(object)instrument).Set(high, low);
    return block.Execute(instrument).ToArray();
}

void Equal(double[] actual, double[] expected, string label)
{
    Check(actual.Length == expected.Length, label);
    for (int i = 0; i < actual.Length; ++i)
        Check(actual[i].Equals(expected[i]) || Math.Abs(actual[i] - expected[i]) < 1e-8,
            $"{label} bar {i}: got {actual[i]:R}, expected {expected[i]:R}");
}

// Independent weighted sums of midpoint changes, with a separate sum for smoothing.
static double[] Expected(double[] x, double a, double b, bool signal)
{
    int start = 0;
    var y = new double[x.Length];
    var adjusted = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            y[i] = double.NaN;
            start = i + 1;
            continue;
        }
        if (i == start) continue;
        adjusted[i] = x[i] - x[start] * Math.Pow(1 - a, i - start);
        for (int j = start + 1; j <= i; ++j)
            adjusted[i] += (x[j] - x[j - 1]) * Math.Pow(1 - a, i - j);
        for (int j = start + 1; j <= i; ++j)
            y[i] += signal ? x[j] * Math.Pow(0.5, i - j + 1)
                           : adjusted[j] * b * Math.Pow(1 - b, i - j);
    }
    return y;
}

var block = new EhlersLeading();
Check(block.Alpha1 == 0.25 && block.Alpha2 == 0.33 && !block.SignalLine, "defaults");
Equal(Run(block, [55, 53, 56], [45, 47, 44]), [0, 4.125, 9.9825], "main");
block.SignalLine = true;
Equal(Run(block, [55, 53, 56], [45, 47, 44]), [0, 25, 37.5], "signal");
var ramp = Enumerable.Range(1, 120).Select(i => (double)i).ToArray();
double[][] cases = [
    [], [3], [3, 5], [0, 0, 0], [-4, -5, -12, 0, 1, 11],
    [double.NaN, 1, 2, double.PositiveInfinity, double.NegativeInfinity, 4, 5, double.NaN],
    Enumerable.Repeat(50d, 70).ToArray(), ramp, ramp.Reverse().ToArray(),
    ramp.Select(v => v < 50 ? 100d : 150d).ToArray(),
    ramp.Select(v => v == 55 ? 125d : 100d).ToArray(),
    ramp.Select(v => v == 33 ? double.NaN : 50200 + 320 * Math.Sin(v / 8)).ToArray()
];
foreach (var (a, b) in new[] { (0.25, 0.33), (0.01, 1), (1, 1), (0.01, 0.01), (1, 0.01), (0.9, 0.6) })
foreach (var signal in new[] { false, true })
foreach (var x in cases)
{
    (block.Alpha1, block.Alpha2, block.SignalLine) = (a, b, signal);
    var high = x.Select((v, i) => v + i % 4).ToArray();
    var low = x.Select((v, i) => v - i % 4).ToArray();
    var y = Run(block, high, low);
    Equal(y, Expected(x, a, b, signal), $"{a}/{b}/{signal}");
    for (int i = 0; i < x.Length; ++i)
        Equal(Run(block, high[..i], low[..i]), y[..i], "prefix");
}
block = new EhlersLeading { Alpha1 = double.NaN, Alpha2 = double.NegativeInfinity };
Equal(Run(block, ramp, ramp), Run(new EhlersLeading(), ramp, ramp), "fallback");
(block.Alpha1, block.Alpha2) = (-1, 3);
Equal(Run(block, ramp, ramp), Expected(ramp, 0.01, 1, false), "clamp");
block = new EhlersLeading();
Equal(Run(block, [50, double.NaN, 50, 50], [50, 50, 50, 50]), [0, double.NaN, 0, 4.125], "high gap");
block.SignalLine = true;
Equal(Run(block, [50, 50, 50, 50], [50, double.PositiveInfinity, 50, 50]), [0, double.NaN, 0, 25], "low gap");
var prices = ramp.Select(i => 10 * Math.Sin(i) + 99).ToArray();
var ema = new EMA { Period = 3 }.Execute(prices);
Equal(Run(block, prices, prices), ema.Select((v, i) => v - prices[0] * Math.Pow(0.5, i)).ToArray(), "EMA seed");
Console.WriteLine($"EhlersLeading: {checks} checks passed.");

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
