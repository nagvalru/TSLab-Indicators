using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new HeikenAshiSmoothed();
var start = new DateTime(2026, 12, 21, 23, 58, 0);
IDataBar Bar(int i, double o, double h, double l, double c) =>
    new DataBar(start.AddMinutes(i), o, h, l, c, 10 + i, 300 + i)
    {
        OriginalFirstIndex = 5 * i,
        OriginalLastIndex = 5 * i + 4,
        IsAdditional = i == 2,
        IsReadonly = i % 2 == 0
    };

int adjusted = 0;
decimal Average(List<decimal> values, int n, int method, decimal last)
{
    var part = values.TakeLast(n).ToArray();
    int k = part.Length;
    if (k == 1) return part[0];
    if (method == 1) return ((n - 1) * last + 2 * part[^1]) / (n + 1);
    if (method == 2 && values.Count > n) return ((n - 1) * last + part[^1]) / n;
    if (method == 3) return part.Select((x, i) => (i + 1) * x).Sum() * 2 / (k * (k + 1));
    if (method != 4) return part.Average();
    // Independent least-squares solution from the covariance and variance.
    decimal xMean = (k - 1) / 2m, yMean = part.Average();
    decimal xy = 0, xx = 0;
    for (int j = 0; j < k; ++j)
    {
        xy += (j - xMean) * (part[j] - yMean);
        xx += (j - xMean) * (j - xMean);
    }
    return yMean + xy / xx * (k - 1 - xMean);
}

IDataBar[] Verify(IDataBar[] bars, bool synthetic = false)
{
    var input = Feed.New(bars, synthetic);
    var raw = bars.Select(b => (b.Open, b.High, b.Low, b.Close, b.Volume, b.Interest)).ToArray();
    var output = block.Execute(input);
    Require(input != output && output.Bars.Count == bars.Length, "Output shape");
    // Check the four native price outputs attached to the same transformed security.
    var opens = new TSLab.Script.Handlers.Open().Execute(output);
    var highs = new TSLab.Script.Handlers.High().Execute(output);
    var lows = new TSLab.Script.Handlers.Low().Execute(output);
    var closes = new TSLab.Script.Handlers.Close().Execute(output);
    Require(opens.Count == bars.Length && highs.Count == bars.Length &&
            lows.Count == bars.Length && closes.Count == bars.Length, "Price series lengths");
    List<decimal>[] inputRows = [[], [], [], []], middle = [[], [], [], []];
    decimal[] reference = new decimal[4];
    decimal nextOpen = 0;
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        Require(opens[i] == b.Open && highs[i] == b.High &&
                lows[i] == b.Low && closes[i] == b.Close, "Native price blocks");
        var src = bars[i];
        var v = raw[i];
        double[] prices = [v.Open, v.High, v.Low, v.Close];
        decimal[] p = new decimal[4];
        for (int j = 0; j < 4; ++j)
        {
            inputRows[j].Add((decimal)prices[j]);
            p[j] = Average(inputRows[j], block.MaPeriod, 3, 0);
        }
        decimal close = p.Average();
        decimal open = i == 0 ? (p[0] + p[3]) / 2 : nextOpen;
        nextOpen = (open + close) / 2;
        middle[0].Add(open);
        middle[1].Add(Math.Max(p[1], Math.Max(open, close)));
        middle[2].Add(Math.Min(p[2], Math.Min(open, close)));
        middle[3].Add(close);
        for (int j = 0; j < 4; ++j)
            reference[j] = Average(middle[j], block.MaPeriod2, block.MaMethod, reference[j]);
        var hi = Math.Max(reference[1], Math.Max(reference[0], reference[3]));
        var lo = Math.Min(reference[2], Math.Min(reference[0], reference[3]));
        if (hi - reference[1] > .00001m || reference[2] - lo > .00001m) ++adjusted;
        bool Near(double x, decimal expected) => Math.Abs(x - (double)expected) <= 2e-10;
        Require(Near(b.Open, reference[0]) && Near(b.Close, reference[3]), "Body");
        Require(Near(b.High, hi) && Near(b.Low, lo), "Extremes");
        Require(b.High >= Math.Max(b.Open, b.Close) && b.Low <= Math.Min(b.Open, b.Close), "Range");
        Require(b.Volume == v.Volume && b.Interest == v.Interest && b.Date == src.Date, "Market data");
        Require(b.OriginalFirstIndex == src.OriginalFirstIndex && b.OriginalLastIndex == src.OriginalLastIndex
                && b.IsReadonly == src.IsReadonly && b.IsAdditional == src.IsAdditional
                && b.FirstTradeId == src.FirstTradeId, "Metadata");
        Require(b != src && (src.Open, src.High, src.Low, src.Close, src.Volume, src.Interest) == v,
                "Input unchanged");
    }
    return output.Bars.ToArray();
}


Require(block.MaMethod == 3 && block.MaPeriod == 6 && block.MaPeriod2 == 2, "Defaults");
var rng = new Random(333);
IDataBar[] sample = Enumerable.Range(0, 257).Select(i =>
{
    double o = rng.Next(-700000, 700000) / 8d, c = o + rng.Next(-5000, 5000) / 8d;
    return Bar(i, o, Math.Max(o, c) + rng.Next(50), Math.Min(o, c) - rng.Next(50), c);
}).ToArray();
var flat = Enumerable.Range(0, 40).Select(i => Bar(i, 100, 100, 100, 100)).ToArray();
bool Same(IDataBar a, IDataBar b) =>
    (a.Open, a.High, a.Low, a.Close) == (b.Open, b.High, b.Low, b.Close);
for (int m = 0; m <= 4; ++m)
{
    block.MaMethod = m;
    block.MaPeriod = 6;
    block.MaPeriod2 = 2;
    foreach (var k in new[] { 0, 1, 2, 3, 5, 6, 7, 10, 40 })
        Require(Verify(flat[..k]).All(b => Same(b, flat[0])), "Original short inputs");
    foreach (int first in new[] { 2, 6, 20 })
    foreach (int second in new[] { 2, 3, 11, 20 })
    {
        block.MaPeriod = first;
        block.MaPeriod2 = second;
        var all = Verify(sample);
        foreach (int k in new[] { 0, 1, 2, 3, 5, 6, 7, 19, 20, 21, 64 })
            Require(Verify(sample[..k]).Zip(all, Same).All(v => v), "Prefix stability");
        Verify(sample[11..], true);
        var changed = sample.ToArray();
        changed[15] = Bar(15, 20, 32, 0, 16);
        var revised = Verify(changed);
        Require(revised.Take(15).Zip(all, Same).All(v => v) && !Same(revised[15], all[15]), "Correction");
        foreach (var x in new[] { double.MaxValue, double.MinValue, double.Epsilon, .1, -3.2, 0 })
        {
            var constant = Enumerable.Range(0, 33).Select(i => Bar(i, x, x, x, x)).ToArray();
            Require(block.Execute(Feed.New(constant)).Bars.All(b => Same(b, constant[0])), "Flat prices");
        }
    }
    if (m < 4) Require(adjusted == 0, "Positive weights preserve the range");
}
Require(adjusted > 0, "Regression range correction exercised");
foreach (var (first, second, method) in new[] { (1, 2, 3), (21, 2, 3), (6, 1, 0), (6, 21, 0), (6, 2, -1), (6, 2, 5) })
{
    block.MaPeriod = first;
    block.MaPeriod2 = second;
    block.MaMethod = method;
    try
    {
        block.Execute(Feed.New(sample));
        throw new InvalidOperationException("Invalid setting accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"HeikenAshiSmoothed: {checks} checks passed, {adjusted} regression ranges extended.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    private bool synthetic;
    public static ISecurity New(IDataBar[] data, bool synthetic = false)
    {
        var instance = Create<ISecurity, Feed>();
        var feed = (Feed)(object)instance;
        feed.bars = data;
        feed.synthetic = synthetic;
        return instance;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => bars,
        "get_OpenPrices" => bars.Select(b => b.Open).ToArray(),
        "get_HighPrices" => bars.Select(b => b.High).ToArray(),
        "get_LowPrices" => bars.Select(b => b.Low).ToArray(),
        "get_ClosePrices" => bars.Select(b => b.Close).ToArray(),
        "get_Symbol" => "Source",
        "get_IntervalInstance" => default(Interval),
        "CloneAndReplaceBars" when synthetic => throw new NotSupportedException(),
        "CloneAndReplaceBars" => New(((IEnumerable<IDataBar>)args![0]!).ToArray()),
        _ => throw new NotSupportedException(m?.Name)
    };
}
