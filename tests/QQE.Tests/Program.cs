using System.Text.Json;
using TSLabIndicators;

var block = new QQE();
int checks = 0;
double[] Run(double[] x, int n = 14, int sf = 5, bool signal = false)
{
    block.RSIperiod = n;
    block.SF = sf;
    block.DrawSignalLine = signal;
    return block.Execute(x).ToArray();
}

void Check(double[] actual, double[] expected, string name, double eps = 2e-9)
{
    if (actual.Length != expected.Length) throw new Exception(name + " length");
    for (int i = 0; i < actual.Length; i++)
    {
        if (double.IsNaN(expected[i]) ? !double.IsNaN(actual[i]) :
            !double.IsFinite(actual[i]) || Math.Abs(actual[i] - expected[i]) > eps)
            throw new Exception($"{name} [{i}] {actual[i]:R} instead of {expected[i]:R}");
        checks++;
    }
}

// Independent reference: explicitly average each side of the first window,
// then use decimal weighted averages and separate upper/lower candidates.
(double[] line, double[] trigger) Oracle(double[] prices, int n, int sf)
{
    var p = prices.Select(x => (decimal)x).ToArray();
    decimal gain = 0, loss = 0, motion = 0, range = 0, line = 0, trigger = 0;
    var lines = Enumerable.Repeat(double.NaN, p.Length).ToArray();
    var signals = lines.ToArray();
    for (int i = 1; i < p.Length; i++)
    {
        decimal u = Math.Max(0, p[i] - p[i - 1]), d = Math.Max(0, p[i - 1] - p[i]);
        if (i <= n)
        {
            gain += u; loss += d;
            if (i < n) continue;
            gain /= n; loss /= n;
        }
        else
        {
            gain = (gain * (n - 1) + u) / n;
            loss = (loss * (n - 1) + d) / n;
        }
        decimal rsi = gain + loss == 0 ? 50 : 100 * gain / (gain + loss);
        if (i == n) line = trigger = rsi;
        else
        {
            decimal previous = line;
            line = (previous * (sf - 1) + rsi * 2) / (sf + 1);
            decimal step = Math.Abs(line - previous);
            motion = i == n + 1 ? step : (motion * (n - 1) + step) / n;
            range = i == n + 1 ? motion : (range * (n - 1) + motion) / n;
            decimal low = line - 4.236m * range, high = line + 4.236m * range;
            if (line > trigger) trigger = previous > trigger ? Math.Max(trigger, low) : low;
            else if (line < trigger) trigger = previous < trigger ? Math.Min(trigger, high) : high;
        }
        lines[i] = (double)line;
        signals[i] = (double)trigger;
    }
    return (lines, signals);
}

if (block.RSIperiod != 14 || block.SF != 5 || block.DrawSignalLine) throw new Exception("defaults");
try { block.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
var flat = Enumerable.Repeat(24d, 70).ToArray();
var rising = Enumerable.Range(1, 70).Select(i => (double)i).ToArray();
var data = Enumerable.Range(0, 193).Select(i => 100 + (double)((i * i * 7 + 5 * i) % 103)).ToArray();
foreach (bool signal in new[] { false, true })
{
    for (int i = 0; i < 15; i++)
        Check(Run(data[..i], 14, 5, signal), Enumerable.Repeat(double.NaN, i).ToArray(), "warm-up");
    foreach (var (x, level) in new[] { (flat, 50d), (rising, 100d), (rising.Reverse().ToArray(), 0d) })
        Check(Run(x, 14, 5, signal)[14..], Enumerable.Repeat(level, x.Length - 14).ToArray(), "one side", 0);
    var full = Run(data, 14, 5, signal);
    for (int j = 0; j <= data.Length; j++) Check(Run(data[..j], 14, 5, signal), full[..j], "prefix", 0);
    foreach (var gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        Check(Run([.. data, gap, .. data], 14, 5, signal), [.. full, double.NaN, .. full], "restart", 0);
    Check(Run(data, 9, 0, signal), Run(data, 10, 1, signal), "low", 0);
    Check(Run(data, 31, 61, signal), Run(data, 30, 60, signal), "high", 0);
    foreach (var shift in new[] { -850, 850 })
        Check(Run(data.Select(x => Math.ScaleB(x, shift)).ToArray(), 14, 5, signal), full, "scale");
    var extreme = Enumerable.Range(0, 60).Select(i => i % 2 == 0 ? -double.MaxValue : double.MaxValue).ToArray();
    Check(Run(extreme, 14, 5, signal), Run(extreme.Select(Math.Sign).Select(x => (double)x).ToArray(), 14, 5, signal), "overflow");
}

Check(Run([.. flat[..20], 115, 102], 14, 1)[20..], [100, 100d * 91 / 105], "after flat");
Check(Run([.. Enumerable.Repeat(100d, 20), 115, 102], 14, 1)[21..], [100d * 15 / 29], "Wilder weight");
Check(Run(Enumerable.Range(0, 15).Select(i => i % 2 == 0 ? 10d : 11d).ToArray())[14..], [50], "equal up and down", 0);
var hold = Run([.. data, .. Enumerable.Repeat(data[^1], 24000)], 14, 1);
Check(hold[data.Length..], Enumerable.Repeat(hold[data.Length - 1], 24000).ToArray(), "long flat", 0);

Check(Run([0, 1, .. new double[24000], double.Epsilon], 14, 1)[^1..], [100], "tiny move after decay", 0);

void Grid(double[] x)
{
    var copy = x.ToArray();
    for (int n = 10; n <= 30; n++)
    for (int sf = 1; sf <= 60; sf++)
    {
        var expected = Oracle(x, n, sf);
        Check(Run(x, n, sf), expected.line, $"main {n}/{sf}");
        Check(Run(x, n, sf, true), expected.trigger, $"signal {n}/{sf}");
    }
    if (!copy.SequenceEqual(x)) throw new Exception("modified source");
}
Grid(data);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Grid(file.RootElement.GetProperty("BarC").EnumerateArray().Select(e => e.GetDouble()).ToArray());
}
Console.WriteLine($"QQE: {checks} checks passed.");
