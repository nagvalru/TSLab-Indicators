using System.Text.Json;
using TSLabIndicators;

var model = new TrueSI();
if ((model.First_R, model.Second_S) != (5, 8)) throw new Exception("Defaults");
int checks = 0;
IList<double> Run(double[] input, int r = 5, int s = 8)
{
    model.First_R = r;
    model.Second_S = s;
    var output = model.Execute(input);
    if (output.Count != input.Length) throw new Exception("Length");
    ++checks;
    return output;
}
void Check(double value, double expected, double tolerance = 0)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > tolerance))
        throw new Exception($"Got {value:R}, expected {expected:R}");
    ++checks;
}
void Same(IList<double> x, IList<double> y, double tolerance = 0)
{
    Check(x.Count, y.Count);
    for (int i = 0; i < x.Count; ++i) Check(x[i], y[i], tolerance);
}

// Calculate each EMA independently using a decimal weighted sum.
decimal[] Ema(decimal[] input, int length)
{
    var result = new decimal[input.Length];
    for (int i = 1; i < input.Length; ++i)
        result[i] = ((length - 1) * result[i-1] + 2 * input[i]) / (length + 1);
    return result;
}
void Verify(double[] prices)
{
    var moves = new decimal[prices.Length];
    for (int i = 1; i < moves.Length; i++)
        moves[i] = (decimal)prices[i] - (decimal)prices[i-1];
    var sizes = Array.ConvertAll(moves, Math.Abs);
    for (int r = 3; r <= 50; r++)
    {
        var changes = Ema(moves, r);
        var absolute = Ema(sizes, r);
        for (int s = 6; s <= 20; s++)
        {
            var a = Ema(changes, s);
            var b = Ema(absolute, s);
            var actual = Run(prices, r, s);
            for (int i = 0; i < actual.Count; ++i)
            {
                if (Math.Abs(actual[i]) > 100) throw new Exception("Outside scale");
                Check(actual[i], b[i] == 0 ? 0 : (double)(100 * a[i] / b[i]), 1e-8);
            }
        }
    }
}

Same(Run([]), Array.Empty<double>());
Same(Run([1]), new double[] { 0 });
Same(Run([1, 2, 2, 3]), new double[] { 0, 100, 100, 100 });
Same(Run([3, 3, 3, 2]), new double[] { 0, 0, 0, -100 });
Same(Run(Enumerable.Repeat(50.3, 320).ToArray()), new double[320]);
Check(Run([0, 4, -1], 3, 7)[2], 0);
Check(Run([0, double.Epsilon])[1], 100);
Check(Run([double.MaxValue, -double.MaxValue])[1], -100);
Check(Run([-double.MaxValue, double.MaxValue])[1], 100);
var huge = new[] { -1d, 1, -0.5, 0.25, 0, -1, 1, 1, 0 };
Same(Run(huge.Select(x => x * double.MaxValue).ToArray()), Run(huge), 1e-12);

// After changes of +3 and -1 the tail is a sum of two impulse responses.
// Use their closed-form ratio, which stays finite when both powers underflow.
var tail = new double[20001];
Array.Fill(tail, 2);
tail[0] = 0;
tail[1] = 3;
tail[^1] = 1;
foreach (var (r, s) in new[] { (3, 6), (50, 20), (10, 10), (6, 20), (20, 6), (5, 8) })
{
    double u = (r - 1d) / (r + 1), v = (s - 1d) / (s + 1);
    double q = Math.Min(u, v) / Math.Max(u, v);
    var values = Run(tail, r, s);
    for (int i = 2; i < tail.Length - 1; ++i)
    {
        double ratio = (u == v ? (i - 1d) / i : (1 - Math.Pow(q, i-1)) / (1 - Math.Pow(q, i)))
            / Math.Max(u, v);
        Check(values[i], 100 * (3 - ratio) / (3 + ratio), 1e-9);
    }
    Check(values[^1], -100);
    Same(Run(tail.Select(x => x * double.Epsilon).ToArray(), r, s), values, 1e-10);
}

var rng = new Random(197);
var mixed = Enumerable.Range(0, 325).Select(i => rng.Next(-3000, 3001) / 8d).ToArray();
Verify(mixed);
var full = Run(mixed);
Same(Run(mixed.Select(x => x + 4096).ToArray()), full);
Same(Run(mixed.Select(x => -x).ToArray()), full.Select(x => -x).ToArray());
foreach (var power in new[] { -1000, -500, 500, 1000 })
    Same(Run(mixed.Select(x => Math.ScaleB(x, power)).ToArray()), full, 1e-12);
Same(Run(mixed, 6, 20), Run(mixed, 20, 6), 1e-11);
for (int k = 1; k < mixed.Length; ++k)
    Same(Run(mixed[..k]), full.Take(k).ToArray());
foreach (var bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var joined = Run([.. mixed, bad, bad, .. mixed]);
    Check(joined[mixed.Length], double.NaN);
    Check(joined[mixed.Length + 1], double.NaN);
    Same(joined.Skip(mixed.Length + 2).ToArray(), full);
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("BarC").EnumerateArray().Select(p => p.GetDouble()).ToArray());
}
Console.WriteLine($"TrueSI: {checks} checks passed.");
