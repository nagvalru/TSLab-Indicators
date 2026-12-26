using TSLabIndicators;
using TSLab.Script.Handlers;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Same(IList<double> a, IList<double> b, double tolerance = 1e-9)
{
    Require(a.Count == b.Count, "Length mismatch");
    for (int i = 0; i < a.Count; i++)
        if (!(double.IsNaN(a[i]) && double.IsNaN(b[i])))
            Require(Math.Abs(a[i] - b[i]) <= tolerance, $"Index {i}: {a[i]:R} vs {b[i]:R}");
}

// Independent check using a cascade of exponential averages.
static double[] Reference(double[] prices, int length)
{
    double alpha = 2 / (2 + 0.45 * (length - 1));
    double[] Average(double[] x)
    {
        var r = x.ToArray();
        for (int i = 1; i < x.Length; ++i)
            r[i] = alpha * x[i] + (1 - alpha) * r[i - 1];
        return r;
    }
    var m = Average(prices);
    var dema = m.Zip(Average(m), (x, y) => 2 * x - y).ToArray();
    return Average(Average(dema));
}

var block = new JsMA();
Require(block.Length == 15, "Default period");
Require(block.Execute(Array.Empty<double>()).Count == 0, "Empty series");
try { block.Execute(null!); throw new Exception("null input"); }
catch (ArgumentNullException) { }
Same(block.Execute(new[] { -3.0 }), new[] { -3.0 });
Same(block.Execute(new[] { 100d, 101d }), new[] { 100d, 100.02461106873123 });
double[] prices = Enumerable.Range(0, 1000)
    .Select(i => 48000 + Math.Cos(i / 6d) * 114 + i % 23 - (i > 785 ? 313 : 0)).ToArray();
double[] original = prices.ToArray();
double[] impulse = Enumerable.Range(0, 256).Select(i => i == 43 ? 1d : 0d).ToArray();
for (int length = 5; length <= 50; length++)
{
    block.Length = length;
    foreach (var x in new[] { prices, impulse })
        Same(block.Execute(x), Reference(x, length));
    foreach (var price in new[] { 0d, 100d, -0.07, 1e20 })
    {
        var flat = Enumerable.Repeat(price, 512).ToArray();
        Same(block.Execute(flat), flat, 0);
    }
}
foreach (var (n, p) in new[] { (21, 10), (41, 19) })
{
    block.Length = n;
    var ema = new EMA { Period = p };
    var dema = new DEMA { Period = p }.Execute(prices);
    Same(block.Execute(prices), ema.Execute(ema.Execute(dema)));
}
foreach (var (raw, clamped) in new[] { (int.MinValue, 5), (int.MaxValue, 50) })
    Same(new JsMA { Length = raw }.Execute(prices), new JsMA { Length = clamped }.Execute(prices), 0);

block.Length = 15;
var full = block.Execute(prices);
for (int n = 0; n <= prices.Length; ++n)
    Same(block.Execute(prices[..n]), full.Take(n).ToArray(), 0);
foreach (double gap in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var part = prices.Take(100).ToArray();
    var series = new[] { gap }.Concat(part).Concat(new[] { gap, gap }).Concat(part).ToArray();
    var result = block.Execute(series);
    Require(double.IsNaN(result[0]) && double.IsNaN(result[101]) && double.IsNaN(result[102]), "Invalid value");
    Same(result.Skip(1).Take(100).ToArray(), result.Skip(103).ToArray(), 0);
    Same(result.Skip(103).ToArray(), full.Take(100).ToArray(), 0);
}
var revised = prices.ToArray();
revised[200] += 350;
var changed = block.Execute(revised);
Require(changed.Take(200).SequenceEqual(full.Take(200)) && changed[200] > full[200], "Correction");
Require(prices.SequenceEqual(original), "Input mutated");
Same(full, block.Execute(prices), 0);
var bounce = Enumerable.Repeat(100d, 10).Concat(new[] { 90d, 80d, 97d }).ToArray();
var slow = block.Execute(bounce);
var fast = new EMA { Period = 15 }.Execute(bounce);
Require(fast[^1] > fast[^2] && slow[^1] < slow[^2], "Short bounce");
Console.WriteLine("OK JsMA: 46 periods, flat, impulse, two native cascades, gaps, boundaries, corrections, bounce, 1001 prefixes.");
