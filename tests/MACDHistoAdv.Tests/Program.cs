using System.Text.Json;
using TSLabIndicators;

int checks = 0, real = 0;
var defaults = new MACDHistoAdv();
if ((defaults.EMAfp, defaults.EMAsp, defaults.EMAsignal, defaults.EMANoiseFilter, defaults.RedHistogram)
    != (12, 26, 9, 5, false)) throw new Exception("defaults");

double[] Run(double[] input, int f = 12, int s = 26, int p = 9, int q = 5, bool red = false) =>
    new MACDHistoAdv { EMAfp = f, EMAsp = s, EMAsignal = p, EMANoiseFilter = q, RedHistogram = red }
        .Execute(input).ToArray();

void Check(double value, double expected, string label, double error = 0)
{
    checks++;
    if (expected.Equals(value) || double.IsFinite(value) && Math.Abs(value - expected) <= error) return;
    throw new Exception($"{label} got {value:R}, expected {expected:R}");
}

// The reference uses the definition directly. No slope or residual filters.
void Compare(double[] input, int f = 12, int s = 26, int p = 9, int q = 5)
{
    var copy = input.ToArray();
    var green = Run(input, f, s, p, q);
    var red = Run(input, f, s, p, q, true);
    var all = Run(input, f, s, p, 1);
    var none = Run(input, f, s, p, 1, true);
    if (!copy.SequenceEqual(input) || new[] { green, red, all, none }.Any(t => t.Length != input.Length))
        throw new Exception("length or source");

    static decimal Next(decimal prior, decimal x, int n) => n == 1 ? x : prior + 2 * (x - prior) / (n + 1m);
    decimal a = 0, b = 0, u = 0, v = 0, c = 0, d = 0, filter = 0;
    bool reset = true;
    for (int i = 0; i < input.Length; i++)
    {
        if (!double.IsFinite(input[i]))
        {
            foreach (var row in new[] { green, red, all, none }) Check(row[i], double.NaN, "gap");
            reset = true;
            continue;
        }
        decimal x = (decimal)input[i];
        if (reset)
        {
            a = b = u = v = x;
            c = d = filter = 0;
            reset = false;
        }
        a = Next(a, x, f);
        u = Next(u, a, f);
        b = Next(b, x, s);
        v = Next(v, b, s);
        decimal line = (2 * a - u) - (2 * b - v);
        c = Next(c, line, p);
        d = Next(d, c, p);
        decimal h = line - (2 * c - d);
        filter = Next(filter, h, q);
        bool below = h < filter;
        Check(below ? red[i] : green[i], (double)h, $"H[{i}]({f},{s},{p},{q})", 1e-9);
        Check(below ? green[i] : red[i], 0, "inactive");
        Check(green[i] + red[i], all[i], "filter leaves height intact");
        Check(none[i], 0, "filter period one");
    }
}

foreach (var (f, s, p, q) in new[] { (0, 20, 9, 5), (12, -1, 9, 5), (12, 26, 0, 5), (12, 26, 9, -1) })
{
    try { Run([], f, s, p, q); throw new Exception("invalid"); }
    catch (ArgumentOutOfRangeException) { }
}
Compare([]);
Compare([10]);
Compare([10, 9]);
Compare([1, 2, 1, double.NaN, 900, 899, double.PositiveInfinity, double.NegativeInfinity, 0, -2]);
Compare(Enumerable.Repeat(50_000d, 2048).ToArray());
Compare(Enumerable.Repeat(0.1, 1024).ToArray());
Compare(Enumerable.Range(0, 180).Select(i => i == 30 ? 100d : 0d).ToArray());
Compare([50000, 50002, 50005], 1, 3, 3, 3);
Check(Run([0, 2, 5], 1, 3, 3, 3)[2], 0.0625, "touch");
Check(Run([0, 2, 5 - 1e-11], 1, 3, 3, 3)[2], 0, "just below");
Check(Run([0, 2e-90, 5.01e-90], 1, 3, 3, 3, true)[2], 0, "tiny above");
Check(Run([0, 2e-90, 4.99e-90], 1, 3, 3, 3)[2], 0, "tiny below");

var random = new Random(213);
var data = Enumerable.Range(0, 98).Select(_ => (double)random.Next(50000, 50100)).ToArray();
foreach (int f in new[] { 1, 5, 12, 20, 26, 35, 100, 120 })
    foreach (int s in new[] { 1, 5, 12, 20, 26, 100, 120, 200 })
        foreach (int p in new[] { 1, 5, 9, 10, 20, 50, 100 })
            foreach (int q in new[] { 1, 5, 10, 15, 20, 50, 100 })
                Compare(data, f, s, p, q);

foreach (bool red in new[] { false, true })
{
    var expected = Run(data, red: red);
    if (!Run(data[..45], red: red).SequenceEqual(expected[..45])) throw new Exception("prefix");
    if (!Run(data.Select(x => x + 1e12).ToArray(), red: red).SequenceEqual(expected))
        throw new Exception("offset");
    var block = new MACDHistoAdv { RedHistogram = red };
    block.Execute([1, 2, 9, double.NaN]);
    if (!block.Execute(data).SequenceEqual(expected)) throw new Exception("leaked state");
}

// Decimal reference with 100 significant digits on x[i] = i. Subtracting
// rounded DEMA prices can incorrectly put bars 449-453 in the green series.
var ramp = Enumerable.Range(0, 512).Select(i => (double)i).ToArray();
var r = Run(ramp, red: true);
var g = Run(ramp);
Check(r[449], 8.253300637104338e-14, "ramp", 2e-25);
for (int i = 449; i <= 453; i++)
{
    Check(g[i], 0, "ramp color");
    if (!(r[i] > 0)) throw new Exception("lost positive red bar");
}
var extreme = Enumerable.Range(0, 512).Select(i => i % 2 == 0 ? 1.0 : -1.0).ToArray();
var scaled = Run(extreme.Select(x => x * double.MaxValue).ToArray());
var normal = Run(extreme);
for (int i = 0; i < scaled.Length; i++)
    Check(scaled[i] / double.MaxValue, normal[i], "extreme", 2e-14);

foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    double[] prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
    foreach (var (f, s, p, q) in new[] { (12, 26, 9, 5), (12, 26, 9, 10), (5, 200, 5, 100), (120, 20, 100, 5), (120, 200, 100, 100) })
        Compare(prices, f, s, p, q);
    real += prices.Length;
}
Console.WriteLine($"MACDHistoAdv passed {checks} values, real bars {real}.");
