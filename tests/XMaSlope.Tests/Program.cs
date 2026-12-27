using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checks = 0;
var defaults = new XMaSlope();
if (defaults.BarsNumber != 1 || defaults.Sense != 3 || defaults.Smooth != 0 ||
    defaults.SmoothPhase != 0 || defaults.Execute(null!).Count != 0)
    throw new Exception("Defaults or null input");

static XMaSlope Filter(int lag, double threshold, int period = 0, int phase = 0) =>
    new() { BarsNumber = lag, Sense = threshold, Smooth = period, SmoothPhase = phase };

void Check(XMaSlope f, double[] x, IList<double> expected)
{
    var copy = x.ToArray();
    var y = f.Execute(x);
    if (y.Count != x.Length || y.Count != expected.Count || !x.SequenceEqual(copy))
        throw new Exception("Length or input mutation");
    for (int i = 0; i < x.Length; ++i)
    {
        if (!y[i].Equals(expected[i]))
            throw new Exception($"lag={f.BarsNumber} threshold={f.Sense} period={f.Smooth} phase={f.SmoothPhase} bar {i}: expected {expected[i]} got {y[i]}");
        ++checks;
    }
}

const double gap = double.NaN;
Check(defaults, [], []);
Check(defaults, [0], [0]);
Check(defaults, [10, 13, 9, 6, 10], [0, 0, -4, 0, 4]);
Check(Filter(2, 3), [10, 12, 14, 15, 11, 10], [0, 0, 4, 0, 0, -5]);
Check(Filter(1, 0.5), [1, 1.5, 0.75, 0.25, 1.125], [0, 0, -0.75, 0, 0.875]);
Check(Filter(1, 0), [2, 2, 0, -5, -4], [0, 0, -2, -5, 1]);
Check(Filter(10, 0, 20, 100), [5, 10], [0, 0]);
Check(Filter(2, 0), [9, 11, gap, 14, 19, 13, gap, gap, 4], [0, 0, gap, 0, 0, -1, gap, gap, 0]);
Check(defaults, [0, double.PositiveInfinity, 11, 15, double.NegativeInfinity], [0, gap, 0, 4, gap]);
Check(defaults, [double.MinValue, double.MaxValue, 0, 4], [0, gap, 0, 4]);
Check(defaults, [0, Math.BitDecrement(3.0)], [0, 0]);
Check(defaults, [0, Math.BitIncrement(3.0)], [0, Math.BitIncrement(3.0)]);

var random = new Random(117);
var ticks = Enumerable.Range(0, 512).Select(i => random.Next(-64, 65)).ToArray();
var x = ticks.Select(v => v / 4.0).ToArray();
for (int lag = 1; lag <= 10; ++lag)
{
    for (int k = 0; k <= 200; ++k)
    {
        var expected = new double[x.Length];
        for (int i = lag; i < x.Length; ++i)
        {
            int move = ticks[i] - ticks[i - lag];
            if (10 * Math.Abs(move) > 4 * k) expected[i] = move / 4.0;
        }
        Check(Filter(lag, k / 10.0, 0, 53), x, expected);
    }
}

// Compare smoothing after the threshold with the stand-alone JMA.
void VerifySeries(double[] data)
{
    int lag = 3;
    var raw = new double[data.Length];
    for (int i = lag; i < data.Length; ++i)
    {
        double change = data[i] - data[i - lag];
        if (change > 3 || change < -3) raw[i] = change;
    }
    Check(Filter(lag, 3), data, raw);
    for (int period = 1; period <= 20; ++period)
    {
        foreach (int phase in new[] { -100, -73, -1, 0, 1, 35, 100 })
        {
            var f = Filter(lag, 3, period, phase);
            var expected = new JMA { Length = period, Phase = phase }.Execute(raw);
            Check(f, data, expected);
            foreach (int n in new[] { 0, 1, lag, period, period + 60, period + 61, 190, data.Length - 1 })
                Check(f, data[..n], expected.Take(n).ToArray());
        }
    }
}

VerifySeries(x);
var neutral = Filter(3, 3, 7).Execute(x);
var shifted = Filter(3, 3, 7, 1).Execute(x);
if (neutral.SequenceEqual(shifted)) throw new Exception("A one-unit phase change had no effect");
Check(Filter(3, 3, 7, 1), [..x, gap, ..x], [..shifted, gap, ..shifted]);
Check(Filter(1, 0, 20, 99), Enumerable.Repeat(50.0, 512).ToArray(), new double[512]);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    VerifySeries(file.RootElement.GetProperty("Src").EnumerateArray().Select(v => v.GetProperty("close").GetDouble()).ToArray());
}
Console.WriteLine($"XMaSlope: {checks} values checked.");
