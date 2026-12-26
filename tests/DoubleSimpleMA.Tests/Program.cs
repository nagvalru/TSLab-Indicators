using System.Diagnostics;
using System.Globalization;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checkedValues = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checkedValues;
}

void Equal(double actual, double expected, string message) =>
    Check(Math.Abs(actual - expected) < 1e-8, $"{message}: {actual:R} != {expected:R}");

// Recompute both windows independently, including partial windows at a fresh start.
double[] Reference(double[] prices, int n)
{
    var simple = new double[prices.Length];
    var value = new double[prices.Length];
    int start = 0;
    for (int i = 0; i < value.Length; ++i)
    {
        if (!double.IsFinite(prices[i]))
        {
            value[i] = double.NaN;
            start = i + 1;
            continue;
        }
        int left = Math.Max(start, i - n + 1);
        simple[i] = prices[left..(i + 1)].Average();
        value[i] = i - start <= n ? prices[i] : 2 * simple[i] - simple[left..(i + 1)].Average();
    }
    return value;
}

var block = new DoubleSimpleMA();
Check(block.DsmaPeriod == 14, "default");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
var rise = Enumerable.Range(1, 200).Select(i => (double)i).ToArray();
var line = block.Execute(rise);
Check(line.Take(15).SequenceEqual(rise.Take(15)), "raw through N+1");
Equal(line[15], 191.0 / 14, "first corrected point");
for (int i = 26; i < rise.Length; ++i) Equal(line[i], rise[i], "linear trend");
var step = rise.Select(i => i <= 50 ? 100.0 : 150).ToArray();
var jump = block.Execute(step);
Equal(jump[63], 150 + 50 * 13.0 / 28, "overshoot at N");
Equal(jump[76], 150, "settled after 2N-1");
var wave = rise.Select(i => 47600 + 320 * Math.Sin(i / 7.0) + i % 17 * 1.47).ToArray();
var broken = (double[])wave.Clone();
broken[0] = broken[42] = broken[43] = broken[160] = double.NaN;
broken[133] = double.PositiveInfinity;
broken[156] = double.NegativeInfinity;
foreach (int n in new[] { 3, 4, 5, 14, 20, 49, 50 })
{
    block.DsmaPeriod = n;
    foreach (var x in new[] { rise, step, wave, broken, wave.Reverse().ToArray(),
        wave.Select(p => -p / 1000).ToArray(), new double[142],
        Enumerable.Repeat(50.0, 115).ToArray(), new double[] { 17, -4, 3, 0, 13, 5 } })
    {
        var copy = x.ToArray();
        var expected = Reference(x, n);
        var actual = block.Execute(x);
        Check(x.SequenceEqual(copy) && actual.Count == x.Length, "immutable source and length");
        for (int i = 0; i < x.Length; ++i)
        {
            if (double.IsNaN(expected[i])) Check(double.IsNaN(actual[i]), "gap");
            else Equal(actual[i], expected[i], $"N={n} bar {i + 1}");
        }
        for (int m = 1; m < x.Length; ++m)
            Check(block.Execute(x[..m]).SequenceEqual(actual.Take(m)), "closed bars changed");
    }
}
foreach (int n in new[] { -2, 0, 1, 2, 51, 100 })
{
    block.DsmaPeriod = n;
    var limit = new DoubleSimpleMA { DsmaPeriod = Math.Clamp(n, 3, 50) };
    Check(block.Execute(wave).SequenceEqual(limit.Execute(wave)), "period bounds");
}
block.DsmaPeriod = 14;
Check(block.Execute(step).SequenceEqual(jump), "parameters restored");
Check(block.Execute(rise).SequenceEqual(line), "source changed");
Console.WriteLine($"DoubleSimpleMA OK, {checkedValues} checks");
var input = Enumerable.Range(0, 100000).Select(i => wave[i % wave.Length]).ToArray();
for (int i = 0; i < 10; ++i) GC.KeepAlive(block.Execute(input));
var sw = Stopwatch.StartNew();
long allocation = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < 20; ++i) GC.KeepAlive(block.Execute(input));
long bytes = GC.GetAllocatedBytesForCurrentThread() - allocation;
Console.WriteLine($"100000 bars {sw.Elapsed.TotalMilliseconds / 20:F3} ms, {bytes / 20} bytes");
