using TSLabIndicators;

var block = new EhlersCyberCycle();
if (block.Alpha != 0.07 || block.Trigger || block.Execute([]).Count != 0) throw new Exception("Defaults");

static double[] Reference(double[] x, decimal alpha)
{
    var y = new decimal[x.Length];
    var s = new decimal[x.Length];
    decimal P(int j) => double.IsNaN(x[j]) ? 0 : (decimal)x[j];
    decimal b = 1 - alpha, q = 1 - alpha / 2;
    for (int i = 3; i < x.Length; i++)
    {
        s[i] = (P(i) + 2 * P(i - 1) + 2 * P(i - 2) + P(i - 3)) / 6;
        y[i] = i < 9 ? (P(i) - 2 * P(i - 1) + P(i - 2)) / 4 :
            q * q * (s[i] - 2 * s[i - 1] + s[i - 2]) + 2 * b * y[i - 1] - b * b * y[i - 2];
    }
    return y.Select(v => (double)v).ToArray();
}

static void Verify(IList<double> actual, double[] expected)
{
    if (actual.Count != expected.Length) throw new Exception("Size");
    for (int i = 0; i < actual.Count; i++)
        if (!double.IsFinite(actual[i]) || Math.Abs(actual[i] - expected[i]) > 1e-10 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"Bar {i}: {actual[i]:R} vs {expected[i]:R}");
}

var random = new Random(445);
var prices = Enumerable.Range(0, 360).Select(i => i == 105 ? double.NaN : random.Next(1000, 1400) / 8d).ToArray();
var copy = prices.ToArray();
foreach (double a in Enumerable.Range(1, 100).Select(i => i / 100d).Concat([0.075, 0.0045]))
{
    block.Alpha = a;
    var expected = Reference(prices, (decimal)a);
    block.Trigger = false;
    var actual = block.Execute(prices);
    Verify(actual, expected);
    block.Trigger = true;
    var trigger = block.Execute(prices);
    if (!trigger.SequenceEqual(actual.Prepend(0d).Take(prices.Length))) throw new Exception("Trigger");
    for (int n = 0; n <= 14; n++)
    {
        foreach (bool signal in new[] { false, true })
        {
            block.Trigger = signal;
            if (!block.Execute(prices[..n]).SequenceEqual((signal ? trigger : actual).Take(n))) throw new Exception("Start");
        }
    }
}
if (!prices.SequenceEqual(copy)) throw new Exception("Input");
block.Trigger = false;
foreach (double bad in new[] { -0.01, 0, 1.00001, double.PositiveInfinity, double.NaN })
{
    block.Alpha = bad;
    try { block.Execute(prices); throw new Exception("Invalid coefficient"); }
    catch (ArgumentOutOfRangeException) { }
}
double stepped = 0.07;
foreach (int direction in new[] { 1, -1, 1 })
{
    int end = direction < 0 ? 1 : (stepped < 0.02 ? 7 : 100);
    while ((int)Math.Round(stepped * 100) != end)
    {
        stepped += direction * .01;
        block.Alpha = stepped;
        var actual = block.Execute(prices);
        block.Alpha = Math.Round(stepped, 2);
        if (!block.Execute(prices).SequenceEqual(actual)) throw new Exception("Step drift");
    }
}
var path = Enumerable.Range(0, 100000).Select(i => (double)((i % 71) * (i % 11))).ToArray();
block.Alpha = .07;
var y = block.Execute(path);
if (!block.Execute(path.Select(x => x + 1e15).ToArray()).SequenceEqual(y)) throw new Exception("Translation");
if (!block.Execute([.. path, 5]).Take(path.Length).SequenceEqual(y)) throw new Exception("Prefix");
foreach (var flat in new[] { 0d, 123.45, double.MaxValue })
    if (block.Execute(Enumerable.Repeat(flat, 100).ToArray()).Any(x => x != 0)) throw new Exception("Constant");
if (block.Execute(Enumerable.Range(0, 100).Select(i => (double)i).ToArray()).Any(x => x != 0)) throw new Exception("Linear");
Console.WriteLine("EhlersCyberCycle OK. 102 coefficients, trigger, short history, steps, 100000 bars.");
