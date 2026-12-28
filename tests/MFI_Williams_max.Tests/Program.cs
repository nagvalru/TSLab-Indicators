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

double[] Run(MFI_Williams_max block, double[] high, double[] low, double[] volume)
{
    var instrument = DispatchProxy.Create<ISecurity, TestSource>();
    ((TestSource)(object)instrument).Set(high, low, volume);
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



var block = new MFI_Williams_max();
Check(block.Period == 1, "default");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { ++checks; }
double gap = double.NaN;
Equal(Run(block, [6, 9, 15, 3], [2, 9, 4, 3], [2, 5, 0, 0]), [2, 0, gap, gap]);
block.Period = 2;
Equal(Run(block, [6, 9, 15, 3], [2, 9, 4, 3], [2, 5, 0, 0]), [2, 1.4, 2.2, gap]);
Equal(Run(block, [8, 8, 8, 8, 8], [2, 2, 2, 2, 2], [12, 3, 3, 0, 0]), [.5, .5, 2, 2, gap]);
Equal(Run(block, [1, 1, 2, 2, 2], [1, 1, 1, 2, 2], [0, 0, 0, 5, 5]), [gap, gap, gap, .2, 0]);
Equal(Run(block, [4, 3, 4, 7], [2, 3, 2, 3], [1, gap, 1, 2]), [2, gap, gap, 2.5]);
block.Period = 3;
Equal(Run(block, [6, 9, 15, 3], [2, 1, 4, 3], [7, 5, 0, 0]), [4d / 7, 8d / 7, 2, 2.8]);

var rng = new Random(166);
var high = Enumerable.Range(0, 560).Select(_ => 100 + rng.Next(50) * .125).ToArray();
var low = high.Select(x => x - rng.Next(20) * .25).ToArray();
var volume = high.Select(_ => rng.Next(8) * .75).ToArray();
var saved = (high.ToArray(), low.ToArray(), volume.ToArray());
var rising = Enumerable.Range(1, 566).Select(i => (double)i).ToArray();
var falling = rising.Reverse().ToArray();
var h = high.ToArray();
var l = low.ToArray();
var v = volume.ToArray();
h[3] = gap;
l[56] = double.NegativeInfinity;
h[60] = double.PositiveInfinity;
v[100] = -1;
v[102] = double.PositiveInfinity;
v[116] = gap;
h[175] = l[175] - 1;
foreach (int n in new[] { int.MinValue, 0, 1, 2, 3, 5, 14, 20, 50, 100, 200, 256, 257, 300, 560, int.MaxValue })
{
    block.Period = n;
    Verify([], [], []);
    Verify([8], [8], [0]);
    Verify([7, 2], [4, 0], [3, 7]);
    Verify(high, low, volume);
    Verify(h, l, v);
    Verify(rising, rising, falling);
    Verify(falling, falling, rising);
    Verify(high, low, new double[high.Length]);
    var full = Run(block, high, low, volume);
    foreach (int k in new[] { 1, 2, 50, 200, 256, 555, 559 })
        Equal(Run(block, high[..k], low[..k], volume[..k]), full[..k]);
}
Equal(high, saved.Item1);
Equal(low, saved.Item2);
Equal(volume, saved.Item3);

if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().ToArray();
    double[] Prices(string name) => bars.Select(x => x.GetProperty(name).GetDouble()).ToArray();
    double[] highs = Prices("high"), lows = Prices("low"), volumes = Prices("volume");
    foreach (int period in new[] { 1, 2, 5, 14, 20, 50, 100, 200 })
    {
        block.Period = period;
        Verify(highs, lows, volumes);
        var key = period == 1 ? "Single" : $"Window{period}";
        Equal(Run(block, highs, lows, volumes), data.RootElement.GetProperty(key).Deserialize<double[]>()!);
    }
}
Console.WriteLine($"MFI_Williams_max: {checks:N0} checks passed.");

void Verify(double[] highs, double[] lows, double[] volumes)
{
    var expected = new double[highs.Length];
    int period = Math.Max(1, block.Period);
    for (int i = 0; i < highs.Length; ++i)
    {
        int start = Math.Max(0, i + 1 - period);
        bool valid = true;
        double max = double.NegativeInfinity, min = double.PositiveInfinity, peak = 0;
        for (int j = start; j <= i; ++j)
        {
            valid &= double.IsFinite(highs[j]) && double.IsFinite(lows[j]) && highs[j] >= lows[j]
                  && double.IsFinite(volumes[j]) && volumes[j] >= 0;
            max = Math.Max(max, highs[j]);
            min = Math.Min(min, lows[j]);
            peak = Math.Max(peak, volumes[j]);
        }
        expected[i] = valid && peak > 0 ? (max - min) / peak : double.NaN;
    }
    Equal(Run(block, highs, lows, volumes), expected);
}

public class TestSource : DispatchProxy
{
    private double[] _high = [], _low = [], _volume = [];
    private IDataBar[] _bars = [];

    public void Set(double[] high, double[] low, double[] volume)
    {
        _high = high;
        _low = low;
        _volume = volume;
        _bars = new IDataBar[high.Length];
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        "get_Volumes" => _volume,
        "get_Bars" => _bars,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
