using System.Reflection;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

var block = new RSIonEMA();
if (block.RSIperiod != 14 || block.Filter != 3) throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
IList<double> Run(Bar[] bars, int n = 14, int length = 3, double tick = 1)
{
    feed.Set(bars);
    feed.Tick = tick;
    block.RSIperiod = n;
    block.Filter = length;
    var output = block.Execute(security);
    if (output.Count != bars.Length) throw new Exception("Length");
    return output;
}
long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || value < 0 || value > 100 || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Reading {checks}: actual {value:R}, expected {expected:R}");
    checks++;
}
void Match(IList<double> a, IList<double> b, double tolerance = 0)
{
    if (a.Count != b.Count) throw new Exception("Output length");
    for (int i = 0; i < a.Count; i++) Check(a[i], b[i], tolerance);
}
static Bar Flat(double v) => new(v, v, v);
var up = Enumerable.Range(1, 200).Select(i => Flat(100 + i)).ToArray();
var down = up.Reverse().ToArray();
var still = Enumerable.Repeat(Flat(123), 200).ToArray();
Run([]);
foreach (int k in new[] { 1, 5, 6, 13, 14 })
    foreach (var x in Run(up[..k])) Check(x, double.NaN);
foreach (double tick in new[] { double.NaN, double.PositiveInfinity, 0, -1 })
    foreach (var x in Run(up, tick: tick)) Check(x, double.NaN);
foreach (var p in new[] { (5, 3), (31, 3), (14, 0), (14, 31) })
{
    try { Run(up, p.Item1, p.Item2); throw new Exception("Invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("Null accepted"); }
catch (ArgumentNullException) { }

// All gains, no losses: the old implementation returned zero on every bar.
var trend = Run(up);
for (int i = 14; i < 77; i++) Check(trend[i], 100 * (1 - Math.Pow(13d / 15, i)), 1e-10);
Check(trend[^1], 100, 1e-8);
Check(Run(up, tick: 0.1)[14], 100);
Check(Run(up, tick: 2)[14], trend[14] / 2);
foreach (var rows in new[] { still, down })
    foreach (var x in Run(rows).Skip(14)) Check(x, 0);
var equal = Enumerable.Repeat(Flat(100), 6).Append(Flat(104)).ToArray();
foreach (var last in new[] { Math.BitDecrement(101d), 101d, Math.BitIncrement(101d) })
{
    double actual = Run([.. equal, Flat(last)], 7)[7];
    if (last > 101 ? actual <= 0 : actual != 0) throw new Exception("EMA slope at equality");
}
// The high changes the weighted close even though the closing series is identical.
Bar[] data = [Flat(100), Flat(101), Flat(100), Flat(101), Flat(100), Flat(101), Flat(100)];
var wick = data.ToArray();
wick[^1] = new Bar(108, 100, 100);
Check(Run(data, 6)[6], 0);
if (Run(wick, 6)[6] <= 0) throw new Exception("Missing wick");

// BTCUSDT M1, Bybit, 2026-12-10, 12:42-15:21.
Bar[] real =
[
    new(48442.9, 48340.1, 48397.3),
    new(48397.3, 48342.1, 48342.1),
    new(48342.2, 48302.8, 48323.7),
    new(48327, 48219, 48229.5),
    new(48265.5, 48215.7, 48265.5),
    new(48265.6, 48220.1, 48231.9),
    new(48266.1, 48231.9, 48239),
    new(48253.6, 48221.6, 48222.1),
    new(48228.8, 48208.3, 48216.6),
    new(48216.6, 48146.6, 48180),
    new(48185.5, 48151.3, 48180.3),
    new(48242.2, 48180.3, 48208.7),
    new(48223.5, 48183.7, 48197),
    new(48231.3, 48192, 48228.6),
    new(48228.7, 48181.9, 48191.7),
    new(48220, 48189.2, 48218.8),
    new(48240, 48202.9, 48230.8),
    new(48238.6, 48215.8, 48218.2),
    new(48260, 48195.7, 48255.2),
    new(48273.9, 48221.2, 48237.1),
    new(48280, 48227.9, 48275.3),
    new(48350, 48275, 48350),
    new(48640.5, 48349.9, 48497.6),
    new(48497.6, 48394.8, 48416.1),
    new(48419.6, 48281, 48309.1),
    new(48377.2, 48298.9, 48364.1),
    new(48372.9, 48331.4, 48346.4),
    new(48359.9, 48320, 48355.3),
    new(48385.3, 48351.1, 48370.9),
    new(48379.5, 48300, 48362.7),
    new(48399, 48357.4, 48391.9),
    new(48410, 48373.5, 48402.7),
    new(48412.3, 48371.3, 48392),
    new(48439.8, 48364.4, 48364.4),
    new(48419.1, 48359.9, 48419),
    new(48500, 48416.6, 48459.1),
    new(48505.2, 48447.1, 48501.1),
    new(48539.9, 48490.2, 48512.6),
    new(48543.9, 48482.5, 48493.7),
    new(48493.7, 48447, 48459.1),
    new(48486, 48435.8, 48435.8),
    new(48439.5, 48405.9, 48415.2),
    new(48465.4, 48415.2, 48460.9),
    new(48491.9, 48429.8, 48431.1),
    new(48467.9, 48431.1, 48448),
    new(48470.5, 48344.2, 48345.4),
    new(48433.5, 48345.4, 48421.8),
    new(48559.2, 48421.8, 48479),
    new(48832, 48020, 48109.9),
    new(48198.3, 47950, 48186.6),
    new(48218.2, 48015.6, 48086.9),
    new(48138, 47950, 48069.9),
    new(48162.2, 47984.3, 48012.2),
    new(48159, 47983.6, 48140.9),
    new(48140.9, 48000, 48092.6),
    new(48148.1, 48006.8, 48065.1),
    new(48138.1, 48021.6, 48069.5),
    new(48121, 48060, 48099),
    new(48145.5, 47987.3, 48037.1),
    new(48087, 47870.1, 47930.2),
    new(48020.6, 47902.7, 48008.8),
    new(48083.9, 47975.5, 48069.8),
    new(48127.3, 48031.3, 48045.5),
    new(48138, 48022.1, 48118),
    new(48149.3, 48094.5, 48136.9),
    new(48144.3, 48054, 48064.7),
    new(48107.4, 48047.8, 48101.6),
    new(48116.9, 47986.8, 48000.2),
    new(48016, 47910.9, 47968.8),
    new(48030.1, 47966.6, 47995.8),
    new(48045.8, 47955.7, 48043.6),
    new(48095.9, 47992.3, 48059.3),
    new(48094.7, 48042.2, 48060.9),
    new(48076.1, 48011.9, 48072.4),
    new(48110.7, 48060.9, 48074.1),
    new(48208.5, 48063.9, 48177),
    new(48211.6, 48153, 48153.1),
    new(48176.1, 48119.6, 48120.7),
    new(48160, 48104.5, 48151),
    new(48198, 48126, 48169.3),
    new(48173.6, 48078.3, 48154.6),
    new(48314.7, 48108.8, 48290.4),
    new(48382.4, 48278.8, 48327.1),
    new(48327.1, 48214.4, 48221.8),
    new(48227.9, 48119, 48144),
    new(48270, 48144, 48264),
    new(48333, 48259.2, 48299.4),
    new(48309.8, 48203.2, 48211.8),
    new(48247.9, 48200, 48207.8),
    new(48246.2, 48158.2, 48167.7),
    new(48216.6, 48164.7, 48182.5),
    new(48247.2, 48171.4, 48237),
    new(48243.4, 48192.4, 48205),
    new(48250, 48198.8, 48234.8),
    new(48244.3, 48191.6, 48206.1),
    new(48236.8, 48198.4, 48208.8),
    new(48269.5, 48208.8, 48234.5),
    new(48337.6, 48231.6, 48330.9),
    new(48411.3, 48316.8, 48386.8),
    new(48400, 48322.8, 48338.5),
    new(48382.4, 48326.6, 48326.6),
    new(48411, 48307.5, 48395.7),
    new(48448, 48270.9, 48344),
    new(48378.4, 48307.8, 48360),
    new(48360, 48278.7, 48278.7),
    new(48322.1, 48261.1, 48317.6),
    new(48340.6, 48289.9, 48314.1),
    new(48338.9, 48278.5, 48338),
    new(48573.6, 48316.7, 48516.3),
    new(48692, 48405.3, 48495.3),
    new(48542.9, 48414.7, 48415.2),
    new(48444.1, 48174.5, 48182.4),
    new(48259, 48125.4, 48149.5),
    new(48224.7, 48071.4, 48207.5),
    new(48300, 48087.7, 48091.7),
    new(48171.9, 48083.1, 48118.8),
    new(48266.4, 48112.9, 48207.2),
    new(48207.2, 48087.7, 48116.1),
    new(48239.8, 48110.8, 48196.2),
    new(48257, 48184.5, 48184.5),
    new(48260.6, 48161.6, 48258.3),
    new(48297.7, 48204.9, 48205),
    new(48209.8, 48090, 48128.6),
    new(48232, 48128.6, 48219.9),
    new(48264, 48141, 48141.8),
    new(48161.4, 48070.6, 48075.7),
    new(48075.7, 47967.9, 47985.5),
    new(48136.3, 47985.5, 48123.9),
    new(48219.9, 48082.7, 48148.8),
    new(48238.8, 48113.7, 48209.6),
    new(48237.5, 48153.1, 48164.7),
    new(48210.7, 48152.2, 48163.3),
    new(48213.5, 48124.9, 48127.9),
    new(48223.1, 48112.5, 48219.8),
    new(48295.9, 48205.5, 48239.1),
    new(48275.8, 48136.7, 48136.7),
    new(48141.8, 47940.7, 47940.7),
    new(47998.7, 47765.7, 47858.5),
    new(47940, 47774.3, 47912.2),
    new(47946.3, 47613.7, 47629.1),
    new(47688.1, 47441.7, 47541.8),
    new(47631, 47464.6, 47501.5),
    new(47659.2, 47461.4, 47611.4),
    new(47683.8, 47539.4, 47576.4),
    new(47609.5, 47400, 47461.5),
    new(47484.7, 47316, 47436.3),
    new(47479.6, 47389.8, 47455.9),
    new(47646.3, 47434.8, 47630.5),
    new(47760.4, 47620.1, 47625.8),
    new(47773.9, 47622.1, 47761.5),
    new(47889.3, 47761.5, 47856.2),
    new(48029, 47833.6, 47973.7),
    new(48015.5, 47836.2, 47872.3),
    new(47874.2, 47772.8, 47782.6),
    new(47999.6, 47726.8, 47973.9),
    new(47987.1, 47801.8, 47846.5),
    new(47868, 47730, 47739.1),
    new(47802.8, 47686.2, 47733.7),
    new(47764.1, 47670, 47762.5),
    new(47802.6, 47698.1, 47724.3),
];

// Independent Wilder and EMA recurrences in decimal, using price levels.
// The phase filter is also tested in its own project.
static double[] Expected(Bar[] x, int n, int filter, decimal tick)
{
    decimal previous = 0, ema = 0, gains = 0, losses = 0;
    var raw = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    int valid = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i].high) || !double.IsFinite(x[i].low) || !double.IsFinite(x[i].close))
        {
            valid = 0;
            continue;
        }
        decimal close = (decimal)x[i].close;
        decimal w = (2 * close + (decimal)x[i].high + (decimal)x[i].low) / 4;
        if (++valid == 1) { previous = close; ema = w; gains = losses = 0; continue; }
        decimal before = ema;
        ema += (w - ema) * 2 / (n + 1);
        decimal delta = close - previous;
        previous = close;
        decimal gain = Math.Max(delta, 0), loss = Math.Max(-delta, 0);
        if (valid <= n + 1)
        {
            gains += gain / n;
            losses += loss / n;
        }
        else
        {
            gains += (gain - gains) / n;
            losses += (loss - losses) / n;
        }
        if (valid <= n) continue;
        decimal rsi = gains == 0 ? 0 : 100 / (1 + losses / gains);
        raw[i] = (double)(rsi * (ema - before) / tick);
    }
    return new JMA { Length = filter, Phase = 100 }.Execute(raw)
        .Select(y => Math.Clamp(y, 0, 100)).ToArray();
}
var random = new Random(229);
var mixed = Enumerable.Range(0, 480).Select(i =>
{
    var c = (i % 71 - 23) * 0.25 + random.Next(-19, 20) / 4d;
    return new Bar(c + random.Next(5), c - random.Next(5), c);
}).ToArray();
var gaps = mixed.ToArray();
gaps[28] = gaps[28] with { high = double.PositiveInfinity };
gaps[152] = gaps[152] with { low = double.NaN };
gaps[318] = gaps[318] with { close = double.NegativeInfinity };
foreach (var x in new[] { real, mixed, gaps })
{
    var original = x.ToArray();
    decimal tick = x == real ? 0.1m : 1m;
    for (int n = 6; n <= 30; n++)
    {
        for (int f = 1; f <= 30; f++)
        {
            var full = Run(x, n, f, (double)tick);
            Match(full, Expected(x, n, f, tick), 1e-7);
            if (n is 6 or 14 or 30 && f is 1 or 3 or 30)
            {
                foreach (int k in new[] { n, n + 1, n + f + 60, n + f + 61, x.Length - 1 })
                    Match(Run(x[..k], n, f, (double)tick), full.Take(k).ToArray());
                Match(Run(x, n, f, (double)tick), full);
            }
        }
    }
    if (!original.SequenceEqual(x)) throw new Exception("Input mutated");
}
Match(Run(gaps).Skip(319).ToArray(), Run(gaps[319..]));
Console.WriteLine($"RSIonEMA OK: {checks} checks, {real.Length} BTCUSDT bars, 750 parameter pairs");


public record Bar(double high, double low, double close);
public class Feed : DispatchProxy
{
    public double Tick;
    private IDataBar[] _bars = [];
    private double[] _high = [], _low = [], _close = [];

    public void Set(Bar[] bars)
    {
        _bars = new IDataBar[bars.Length];
        _high = bars.Select(b => b.high).ToArray();
        _low = bars.Select(b => b.low).ToArray();
        _close = bars.Select(b => b.close).ToArray();
    }

    protected override object Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
    {
        "get_Tick" => Tick,
        "get_Bars" => _bars,
        "get_ClosePrices" => _close,
        "get_HighPrices" => _high,
        "get_LowPrices" => _low,
        _ => throw new InvalidOperationException(method?.Name)
    };
}
