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

double[] Run(MARSICD block, double[] high, double[] low, double[] close)
{
    var instrument = DispatchProxy.Create<ISecurity, TestSource>();
    ((TestSource)(object)instrument).Set(high, low, close);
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


var block = new MARSICD();
Check((block.DirectPeriod, block.InversePeriod, block.DirectAverage, block.InverseAverage,
       block.DeltaAverage, block.Output) == (14, 14, 5, 5, 5, 0), "defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
double[] FlatBars(MARSICD b, double[] x) => Run(b, x, x, x);

var tie = Enumerable.Repeat(100d, 100).Concat(new double[] {104, 102, 102, 99, 110, 108}).ToArray();
var strict = new MARSICD { DirectPeriod = 3, InversePeriod = 3, DirectAverage = 1, InverseAverage = 1 };
Equal(FlatBars(strict, tie)[100..103], [100, 50, 50]);
strict.Output = 6;
Equal(FlatBars(strict, tie)[100..105], [0, 0, 0, 0, 1]);
strict.Output = 1;
strict.DirectAverage = 3;
Equal(FlatBars(strict, [4, 3, 3, 3]), [0, 0, 100d / 6, 0]);
var rng = new Random(165);
var close = Enumerable.Range(0, 498).Select(i => 10 + Math.Round(rng.NextDouble(), 4)).ToArray();
var high = close.Select(x => x + 3 * rng.NextDouble()).ToArray();
var low = close.Select(x => x - rng.NextDouble()).ToArray();
var original = (high.ToArray(), low.ToArray(), close.ToArray());
var rising = Enumerable.Range(0, 150).Select(i => (double)i).ToArray();
foreach (var (n, m, a, b, d) in new[] { (14,14,5,5,5), (30,1,1,30,30), (1,30,30,1,1),
    (1,1,1,1,1), (30,30,30,30,30), (14,7,5,5,5), (3,19,4,8,2), (0,-1,-3,31,int.MaxValue) })
{
    var t = new MARSICD { DirectPeriod = n, InversePeriod = m, DirectAverage = a,
        InverseAverage = b, DeltaAverage = d };
    Verify(t, high, low, close);
    foreach (var x in new[] { Array.Empty<double>(), [1], [1, 0, -1], rising, rising.Reverse().ToArray(),
        new double[140], tie })
        Verify(t, x, x, x);
    foreach (int i in Enumerable.Range(0, 7))
    {
        t.Output = i;
        double[] full = Run(t, high, low, close);
        foreach (int k in new[] { 1, 4, 5, 30, 70, 371, 497 })
            Equal(Run(t, high[..k], low[..k], close[..k]), full[..k]);
        var h = high.ToArray();
        var l = low.ToArray();
        var c = close.ToArray();
        h[50] = double.NaN;
        l[117] = double.PositiveInfinity;
        c[218] = double.NegativeInfinity;
        var y = Run(t, h, l, c);
        Equal(y, full[..50].Concat([double.NaN])
            .Concat(Run(t, h[51..117], l[51..117], c[51..117])).Concat([double.NaN])
            .Concat(Run(t, h[118..218], l[118..218], c[118..218])).Concat([double.NaN])
            .Concat(Run(t, h[219..], l[219..], c[219..])).ToArray());
    }
}
Equal(high, original.Item1);
Equal(low, original.Item2);
Equal(close, original.Item3);
Equal(Run(new MARSICD { Output = 7 }, high, low, close), Run(block, high, low, close));

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    double[] Prices(string name) => bars.Select(x => x.GetProperty(name).GetDouble()).ToArray();
    double[] h = Prices("high"), l = Prices("low"), c = Prices("close");
    Verify(new MARSICD(), h, l, c);
    var keys = new[] { "Actual", "AvgA", "Reverse", "AvgR", "Delta", "Smoothed", "Cross" };
    for (int i = 0; i < keys.Length; i++)
    {
        var y = Run(new MARSICD { Output = i }, h, l, c);
        var native = data.RootElement.GetProperty(keys[i]).Deserialize<double[]>()!;
        int first = i == 5 ? 8 : 0;
        Equal(y[first..], native[first..]);
    }
}
Console.WriteLine($"MARSICD: {checks:N0} checks passed.");

void Verify(MARSICD t, double[] h, double[] l, double[] c)
{
    int Bound(int p) => Math.Clamp(p, 1, 30);
    var price = c.Select((v,i) => (v * 2 + h[i] + l[i]) / 4).ToArray();
    double[] Rsi(int period)
    {
        double g = 0, loss = 0, k = 2.0 / (1 + Bound(period));
        return price.Select((v,i) =>
        {
            double move = i == 0 ? 0 : v - price[i - 1];
            g = (1 - k) * g + k * Math.Max(0, move);
            loss = (1 - k) * loss + k * Math.Max(0, -move);
            return loss == 0 ? 100 : 100 * g / (g + loss);
        }).ToArray();
    }
    double[] Average(double[] series, int n, int offset = 0) => series.Select((_, i) =>
        i < n - 1 + offset ? 0 : series[(i + 1 - n)..(i + 1)].Select((v, j) => v * (j + 1)).Sum()
                                    / (n * (n + 1) / 2)).ToArray();
    double[] direct = Rsi(t.DirectPeriod), inverse = Rsi(t.InversePeriod).Select(v => 100 - v).ToArray();
    int r = Bound(t.DirectAverage), s = Bound(t.InverseAverage), start = Math.Max(r, s) - 1;
    double[] a = Average(direct, r), b = Average(inverse, s);
    var delta = a.Select((v,i) => i < start ? 0 : v - b[i]).ToArray();
    var smoothed = Average(delta, Bound(t.DeltaAverage), start);
    var signal = delta.Select((v,i) => i > start && delta[i - 1] * v < 0 ? (double)Math.Sign(v) : 0).ToArray();
    int index = 0;
    foreach (var expected in new[] { direct, a, inverse, b, delta, smoothed, signal })
    {
        t.Output = index++;
        Equal(Run(t, h, l, c), expected);
    }
}

public class TestSource : DispatchProxy
{
    private double[] _high = [], _low = [], _close = [];
    private IDataBar[] _bars = [];

    public void Set(double[] high, double[] low, double[] close)
    {
        _high = high;
        _low = low;
        _close = close;
        _bars = new IDataBar[high.Length];
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        "get_ClosePrices" => _close,
        "get_Bars" => _bars,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
