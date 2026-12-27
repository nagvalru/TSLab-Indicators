using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
    ++checks;
}

// Reference implementation keeps the full history and uses decimal averages.
void Verify(double[] h, double[] l, double[] c, int p, int q, int method, double factor)
{
    var block = new HighLowBands { BaseMaPeriod = p, HLvoltyMAperiod = q, MaMode = method, Factor = factor };
    var output = new IList<double>[3];
    for (int line = 0; line < 3; line++)
    {
        block.BandMode = line;
        output[line] = block.Execute(h, l, c);
        Check(output[line].Count == c.Length, "length");
    }
    var prices = new List<decimal>();
    var spans = new List<decimal>();
    var ranges = new List<decimal>();
    decimal center = 0, range = 0;
    decimal Next(List<decimal> a, int period, decimal last) =>
        method == 0 ? a.TakeLast(period).Average() :
        a.Count == 1 ? a[0] : ((period - 1m) * last + 2m * a[^1]) / (period + 1m);

    for (int i = 0; i < c.Length; i++)
    {
        if (!double.IsFinite(c[i]) || !double.IsFinite(h[i]) || !double.IsFinite(l[i]))
        {
            prices.Clear();
            spans.Clear();
            ranges.Clear();
            Check(output.All(x => double.IsNaN(x[i])), "missing data");
            continue;
        }
        prices.Add((decimal)c[i]);
        spans.Add((decimal)h[i] - (decimal)l[i]);
        center = Next(prices, p, center);
        range = Next(spans, q, range);
        ranges.Add(range);
        double offset = factor * Math.Sqrt((double)ranges.TakeLast(q).Average(x => (x - center) * (x - center)));
        for (int line = 0; line < 3; line++)
        {
            double expected = (double)center + (line == 1 ? offset : line == 2 ? -offset : 0);
            if (Math.Abs(output[line][i] - expected) <= 2e-12 * Math.Max(1, Math.Abs(expected))) checks++;
            else throw new Exception($"bar={i} period={p}/{q} method={method} line={line} expected={expected:R} got={output[line][i]:R}");
        }
    }
}

var b = new HighLowBands();
Check(b.Factor == 0.002 && b.MaMode == 1 && b.BandMode == 1 &&
      b.BaseMaPeriod == 10 && b.HLvoltyMAperiod == 30, "defaults");
Check(b.Execute([], [], []).Count == 0, "empty");
Check(b.Execute([2], [], [1]).All(double.IsNaN), "alignment");
var flat = Enumerable.Repeat(100d, 120).ToArray();
Check(b.Execute(flat, flat, flat).All(x => x == 100.2), "factor must be 0.002 from the first bar");
b.BandMode = 2;
Check(b.Execute(flat, flat, flat).All(x => x == 99.8), "lower");
Check(b.Execute([102], [98], [100])[0] == 99.808, "use the actual first range");
foreach (int m in new[] { 0, 1 })
{
    Verify([2,4,8,7], [1,1,1,2], [1,3,6,5], 10, 30, m, .002);
    Verify([0,2,4], [0,1,2], [0,1,3], 1, 1, m, .01);
}
foreach (var bad in new[] { new HighLowBands { MaMode = 2 }, new HighLowBands { BandMode = -1 },
    new HighLowBands { Factor = double.NaN }, new HighLowBands { BaseMaPeriod = 0 },
    new HighLowBands { HLvoltyMAperiod = 0 }, new HighLowBands { Factor = -1 } })
    Check(bad.Execute(flat, flat, flat).All(double.IsNaN), "invalid parameter");

double[] c = Enumerable.Range(0, 402).Select(i => Math.Round(Math.Sin(i * .15) * 15 + i * .12, 4)).ToArray();
double[] h = c.Select((v, i) => v + (i % 7) * .5).ToArray();
double[] l = c.Select((v, i) => v - i % 4).ToArray();
h[42] = double.NaN;
l[95] = double.NegativeInfinity;
c[109] = c[110] = double.NaN;
foreach (int m in new[] { 0, 1 })
{
    foreach (int p in Enumerable.Range(10, 11))
    foreach (int q in Enumerable.Range(10, 31))
        Verify(h, l, c, p, q, m, (1 + (p + q) % 10) * .001);
    Verify(h, l, c, 301, 257, m, .002);
    b.MaMode = m;
    var all = b.Execute(h, l, c);
    Check(b.Execute(h.ToList(), l.ToList(), c.ToList()).SequenceEqual(all), "input type");
    for (int n = 1; n < c.Length; ++n)
        Check(b.Execute(h[..n], l[..n], c[..n]).SequenceEqual(all.Take(n)), "history changed");
}
if (args.Length != 0)
{
    using var doc = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    double[] Series(string key) => doc.RootElement.GetProperty("Src").EnumerateArray()
        .Select(x => x.GetProperty(key).GetDouble()).ToArray();
    foreach (int m in new[] { 0, 1 })
    foreach (int n in new[] { 10, 20 })
    foreach (int q in new[] { 10, 30, 40 })
    foreach (double factor in new[] { .001, .002, .01 })
        Verify(Series("high"), Series("low"), Series("close"), n, q, m, factor);
}
Console.WriteLine($"HighLowBands passed {checks} checks.");
