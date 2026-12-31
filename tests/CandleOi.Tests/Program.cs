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

var block = new CandleOi();
Require(!block.CalcFullCandle, "Default mode");
var start = new DateTime(2026, 12, 21, 23, 58, 0);
IDataBar[] Verify(double[] oi, double[][] trades, bool full, bool unavailable = false, bool synthetic = false)
{
    var bars = oi.Select((v, i) => (IDataBar)new DataBar(start.AddMinutes(i), 74, 81, 69, 77, 550, v)
    {
        OriginalFirstIndex = 5 * i,
        OriginalLastIndex = 5 * i + 4,
        IsAdditional = i == 2,
        IsReadonly = i % 2 == 0
    }).ToArray();
    var input = Feed.New(bars, trades, unavailable, synthetic);
    block.CalcFullCandle = full;
    var output = block.Execute(input);
    Require(input != output && output.Bars.Count == bars.Length, "Output shape");
    Require(((Feed)(object)input).Reads == (full ? bars.Length : 0), "Read only requested trades");
    for (int i = 0; i < bars.Length; ++i)
    {
        var b = output.Bars[i];
        var src = bars[i];
        double[] points = full && !unavailable && trades[i].Length != 0
            ? trades[i] : [oi[Math.Max(i - 1, 0)], oi[i]];
        Require(b.Open == points.First() && b.Close == points.Last(), "Endpoints");
        Require(b.High == points.Max() && b.Low == points.Min(), "Extremes");
        Require(b.Volume == Math.Abs(points.Last() - points.First()), "Net absolute change");
        Require(b.Interest == b.Close && b.Date == src.Date, "Interest and date");
        Require(b.OriginalFirstIndex == src.OriginalFirstIndex && b.OriginalLastIndex == src.OriginalLastIndex
                && b.IsReadonly == src.IsReadonly && b.IsAdditional == src.IsAdditional, "Metadata");
        Require(b != src && src.Interest == oi[i] && src.Volume == 550 && src.Open == 74, "Source unchanged");
    }
    return output.Bars.ToArray();
}

double[] levels = [100, 105, 97, 0, 0, 1.25, 1.25, 0, 1e9];
double[][] observations = [[98, 102, 93, 100], [101, 111, 95, 101], [], [0], [1, 0], [1.25], [], [0, 0], []];
foreach (bool full in new[] { false, true })
{
    var all = Verify(levels, observations, full);
    for (int n = 0; n <= levels.Length; ++n)
    {
        var prefix = Verify(levels[..n], observations[..n], full);
        for (int i = 0; i < n; ++i)
        {
            var a = all[i];
            var b = prefix[i];
            Require((a.Open, a.High, a.Low, a.Close, a.Volume) == (b.Open, b.High, b.Low, b.Close, b.Volume),
                "Future bars cannot change the prefix");
        }
    }
    Verify(levels, observations, full, unavailable: true);
    Verify(levels, observations, full, unavailable: true, synthetic: true);
    Verify([100, 112], [[], []], full);
    Verify([3, 5, 6], [[4], [2, 1, 0], [0, 0]], full);
    Verify([1, 1, 1], [[], [], []], full);
}
var rng = new Random(329);
var series = Enumerable.Range(0, 15000).Select(_ => rng.Next(100000) / 8d).ToArray();
var tape = series.Select(v => Enumerable.Range(0, rng.Next(10)).Select(_ => v + rng.Next(200) / 4d).ToArray()).ToArray();
Verify(series, tape, true);
Verify(series, tape, false);
Verify(series, tape, true);
Console.WriteLine($"CandleOi: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    private double[][] ticks = [];
    private bool unavailable, synthetic;
    public int Reads { get; private set; }

    public static ISecurity New(IDataBar[] data, double[][] trades, bool unavailable, bool synthetic)
    {
        var instance = Create<ISecurity, Feed>();
        var feed = (Feed)(object)instance;
        feed.bars = data;
        feed.ticks = trades;
        feed.unavailable = unavailable;
        feed.synthetic = synthetic;
        return instance;
    }

    private IReadOnlyList<ITrade> Trades(int i)
    {
        ++Reads;
        if (unavailable) throw new NotSupportedException();
        return ticks[i].Select(v => (ITrade)new Tick(v)).ToArray();
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => bars,
        "get_Symbol" => "Source",
        "get_IntervalInstance" => default(Interval),
        "GetTrades" => Trades((int)args![0]!),
        "CloneAndReplaceBars" when synthetic => throw new NotSupportedException(),
        "CloneAndReplaceBars" => New(((IEnumerable<IDataBar>)args![0]!).ToArray(), [], true, false),
        _ => throw new NotSupportedException(m?.Name)
    };
}

public sealed class Tick(double interest) : ITrade
{
    public double OpenInterest => interest;
    public double Price => 150;
    public double Quantity => 23;
    public DateTime Date => default;
    public TradeNumber TradeNo => default;
    public TradeDirection Direction => default;
    public IDataBar ToBar(Interval interval) => throw new NotSupportedException();
    public IDataBar ToBar(DateTime date) => throw new NotSupportedException();
    public IDataBar ToOneTickBar() => throw new NotSupportedException();
    public bool Equals(ITrade? other) => ReferenceEquals(this, other);
}
