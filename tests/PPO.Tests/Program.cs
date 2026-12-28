using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(double value, double expected, string label, double relative = 3e-12)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > relative * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"{label} expected {expected:R}, got {value:R}");
    checks++;
}

var ppo = new PPO();
if (ppo.Period1 != 12 || ppo.Period2 != 26 || ppo.Execute(Array.Empty<double>()).Count != 0)
    throw new Exception("defaults or empty input");
try { ppo.Execute(null!); throw new Exception("null input"); } catch (ArgumentNullException) { }

// The same percentage applies after multiplying all prices by a positive constant.
var two = ppo.Execute(new double[] { 10, 11 });
Check(two[0], 0, "seed");
Check(two[1], 100 * (2d / 13 - 2d / 27) / (10 + 2d / 27), "one change");
Check(ppo.Execute(new double[] { 1e307, 5e307 })[1],
      100 * (8d / 13 - 8d / 27) / (1 + 8d / 27), "multiply after division");
Check(ppo.Execute(new double[] { 1e-250, 5e-250 })[1],
      100 * (8d / 13 - 8d / 27) / (1 + 8d / 27), "tiny prices");
var extremes = ppo.Execute(new[] { double.MaxValue, -double.MaxValue, 0d });
var normal = ppo.Execute(new[] { 1d, -1d, 0d });
for (int i = 0; i < 3; i++) Check(extremes[i], normal[i], "opposite extremes");
foreach (double gap in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var after = ppo.Execute(new[] { 50d, 40d, gap, gap, 10d, 11d, gap });
    foreach (int i in new[] { 2, 3, 6 }) Check(after[i], double.NaN, "gap");
    Check(after[4], 0d, "restart");
    Check(after[5], two[1], "after restart");
}

ppo.Period1 = 9;
ppo.Period2 = 5;
foreach (double factor in new[] { 1d, 10d, -1d })
{
    // At index 1 EMA2 is zero. EMA1 must survive and affect index 2.
    var x = ppo.Execute(new[] { factor, -2 * factor, factor, factor });
    Check(x[1], double.NaN, "zero denominator");
    Check(x[2], 56, "preserve state");
    Check(x[3], 10.88, "recovery");
}
Check(ppo.Execute(new[] { 0d, 0d, 0d })[2], double.NaN, "both zero");
var near = ppo.Execute(new[] { 1d, -2 + 1e-10 });
if (!(near[1] > 1e12 && near[1] < 1.3e12)) throw new Exception("near zero");
var clamp = new PPO { Period1 = -1, Period2 = int.MaxValue };
var edge = new PPO { Period1 = 5, Period2 = 100 };
Check(clamp.Execute(new double[] { 9, 8 })[1], edge.Execute(new double[] { 9, 8 })[1], "limits");

// Independent weighted recurrence, decimal arithmetic. Cache each period
// only in this test so every pair can be checked on the full price history.
void Verify(double[] prices)
{
    var averages = new decimal[101][];
    for (int n = 5; n <= 100; ++n)
    {
        var row = averages[n] = new decimal[prices.Length];
        row[0] = (decimal)prices[0];
        for (int i = 1; i < row.Length; ++i)
            row[i] = ((n - 1) * row[i - 1] + 2m * (decimal)prices[i]) / (n + 1);
    }
    for (int a = 5; a <= 100; ++a)
    for (int b = 5; b <= 100; ++b)
    {
        ppo.Period1 = a;
        ppo.Period2 = b;
        var line = ppo.Execute(prices);
        if (line.Count != prices.Length) throw new Exception("length");
        for (int i = 0; i < line.Count; ++i)
        {
            decimal basis = averages[b][i];
            double reference = basis == 0 ? double.NaN : (double)(100m * (averages[a][i] - basis) / basis);
            Check(line[i], reference, "decimal reference");
        }
    }
}

Verify(new double[] { 100, 103, 95, 98 });
Verify(Enumerable.Repeat(50.0, 112).ToArray());
var movement = Enumerable.Range(0, 210).Select(i => i == 22 ? 120d : 80 + Math.Sin(i / 12d)).ToArray();
Verify(movement);
var saved = edge.Execute(movement);
for (int count = 1; count <= movement.Length; count++)
{
    var prefix = edge.Execute(movement[..count]);
    for (int i = 0; i < count; ++i) Check(prefix[i], saved[i], "closed prefix", 0);
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray());
}
Console.WriteLine($"PPO: {checks} checks passed.");
