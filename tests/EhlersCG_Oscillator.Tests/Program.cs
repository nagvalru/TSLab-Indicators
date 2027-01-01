using TSLabIndicators;

var block = new EhlersCG_Oscillator();
if (block.Length != 10 || block.Execute([]).Count != 0) throw new Exception("Defaults");
static void Check(double x, double expected)
{
    if (x.Equals(expected)) return;
    if (!double.IsFinite(x) || !double.IsFinite(expected) || Math.Abs(x - expected) > 2e-13 * Math.Abs(expected))
        throw new Exception($"Expected {expected:R}, received {x:R}");
}

foreach (double x in new[] { 100d, -100, 1e-14, double.Epsilon, 1e307, double.MaxValue })
{
    var y = block.Execute(Enumerable.Repeat(x, 12).ToArray());
    if (y.Take(9).Any(double.IsFinite)) throw new Exception("Warm-up");
    foreach (double z in y.Skip(9)) Check(z, -5.5);
}
var seq = Enumerable.Range(1, 10).Select(i => (double)i).ToArray();
Check(block.Execute(seq)[9], -4);
Check(block.Execute(seq.Reverse().ToArray())[9], -7);
block.Length = 2;
Check(block.Execute([3, -3])[1], 0);
Check(block.Execute([1, Math.BitIncrement(-1d)])[1], -9007199254740992d);
Check(block.Execute([1, Math.BitDecrement(-1d)])[1], 4503599627370495d);
Check(block.Execute([0, 0])[1], 0);
Check(block.Execute([double.NaN, 2])[1], -1);
Check(block.Execute([2, double.NaN])[1], -2);
Check(block.Execute([1, -2])[1], 0);
Check(block.Execute([double.PositiveInfinity, 1, 1])[2], -1.5);
block.Length = 3;
Check(block.Execute([1e30, 1, -1e30])[2], -2e30);
Check(block.Execute([1e30, -2e30, 1e30])[2], 0);
block.Length = int.MaxValue;
Check(block.Execute([1])[0], double.NaN);
block.Length = 1;
try { block.Execute(seq); throw new Exception("Invalid length"); }
catch (ArgumentOutOfRangeException) { }

var rng = new Random(444);
var input = Enumerable.Range(0, 300).Select(i => i % 17 == 0 ? double.NaN : rng.Next(-3000, 10000) / 8d).ToArray();
var copy = input.ToArray();
for (int n = 2; n <= 100; n++)
{
    block.Length = n;
    var y = block.Execute(input);
    for (int i = 0; i < input.Length; i++)
    {
        if (i < n - 1) { Check(y[i], double.NaN); continue; }
        decimal num = 0, den = 0;
        for (int j = i - n + 1; j <= i; j++)
        {
            if (double.IsNaN(input[j])) continue;
            den += (decimal)input[j];
            num += (decimal)input[j] * (i - j + 1);
        }
        Check(y[i], den == 0 ? 0 : (double)(-num / den));
    }
}
if (!input.SequenceEqual(copy)) throw new Exception("Source changed");
block.Length = 10;
var prices = Enumerable.Range(0, 100000).Select(i => 100 + Math.Sin(i * 0.05)).ToArray();
var values = block.Execute(prices);
if (!values.SequenceEqual(block.Execute([.. prices, 101]).Take(values.Count))) throw new Exception("History");
Console.WriteLine("EhlersCG_Oscillator OK. Lengths 2..100, 100000 bars, cancellation, scale, gaps, prefix.");
