using TSLabIndicators;

var sine = new EhlersSinewave();
var lead = new EhlersLeadSine();
int checks = 0;
double maxError = 0;
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(sine.Period == 10 && lead.Period == 10, "Defaults");
foreach (var run in new Func<IList<double>, IList<double>>[] { sine.Execute, lead.Execute })
{
    try { run(null!); throw new Exception("null"); }
    catch (ArgumentNullException) { checks++; }
    foreach (int p in new[] { -1, 0, 1 })
    {
        sine.Period = lead.Period = p;
        try { run([]); throw new Exception("period"); }
        catch (ArgumentOutOfRangeException) { checks++; }
    }
}

void Verify(double[] input, int period = 10)
{
    sine.Period = lead.Period = period;
    var copy = input.ToArray();
    var s = sine.Execute(input);
    var l = lead.Execute(input);
    Check(copy.SequenceEqual(input) && s.Count == input.Length && l.Count == input.Length, "length or mutation");

    // Independent, direct evaluation of the two filters and phase in decimal arithmetic.
    decimal a = .075m * period + .54m;
    decimal Price(int j) => double.IsNaN(input[Math.Max(0, j)]) ? 0 : (decimal)input[Math.Max(0, j)];
    decimal H(decimal[] z, int t)
    {
        decimal At(int j) => j < 0 ? 0 : z[j];
        return a * (.0962m * (At(t) - At(t - 6)) + .5769m * (At(t - 2) - At(t - 4)));
    }
    var w = new decimal[input.Length];
    var d = new decimal[input.Length];
    for (int t = 0; t < input.Length; ++t)
    {
        w[t] = (4 * Price(t) + 3 * Price(t - 1) + 2 * Price(t - 2) + Price(t - 3)) / 10;
        d[t] = H(w, t);
        decimal i = t < 3 ? 0 : d[t - 3];
        decimal q = H(d, t);
        if (i == 0 && q == 0)
        {
            Check(double.IsNaN(s[t]) && double.IsNaN(l[t]), $"zero amplitude {t}");
            continue;
        }
        double phase = Math.Atan2((double)q, (double)i);
        double err = Math.Max(Math.Abs(s[t] - Math.Sin(phase)), Math.Abs(l[t] - Math.Sin(phase + Math.PI / 4)));
        Check(err < 2e-14 && Math.Abs(s[t]) <= 1 && Math.Abs(l[t]) <= 1, $"{period}/{t}, error {err:G17}");
        maxError = Math.Max(maxError, err);
    }
    foreach (int n in new[] { 0, 1, 2, 3, 10, 15, 16, 17, 81, 192 })
    {
        var prefix = input.Take(n).ToArray();
        Check(s.Take(n).SequenceEqual(sine.Execute(prefix)), "sine prefix");
        Check(l.Take(n).SequenceEqual(lead.Execute(prefix)), "lead prefix");
    }
}
var prices = Enumerable.Range(0, 512).Select(i => 110 + i / 32.0 + ((17 * i) % 37) / 8.0).ToArray();
for (int p = 2; p <= 201; p++) Verify(prices, p);
Verify([]);
Verify([10]);
Verify([5, 6, 7, 9], 2);
Verify([10, 11, 14, 13, 12, double.NaN, 10, 9, 13, 14]);
Verify([double.NaN, double.NaN, 1, double.NaN, 1]);
Verify(Enumerable.Range(0, 192).Select(i => i < 80 ? 0d : 1d).ToArray());
Verify(Enumerable.Range(0, 192).Select(i => (double)i).ToArray());
foreach (double v in new[] { 0d, 1d, 10d, 50d, 100d, 1000d, double.MaxValue, -double.MaxValue, double.Epsilon })
{
    var flat = Enumerable.Repeat(v, 120).ToArray();
    Check(sine.Execute(flat).Skip(12).All(double.IsNaN) && lead.Execute(flat).Skip(12).All(double.IsNaN), "constant");
    foreach (double value in new[] { Math.BitIncrement(v), Math.BitDecrement(v) }.Where(double.IsFinite))
    {
        flat[80] = value;
        var s = sine.Execute(flat);
        var l = lead.Execute(flat);
        Check(s[80] == Math.Sign(value - v) && Math.Abs(l[80] - s[80] / Math.Sqrt(2)) < 1e-15, "one ULP");
        Check(s.Skip(96).All(double.IsNaN) && l.Skip(96).All(double.IsNaN), "finite memory");
    }
}
foreach (int p in new[] { 2, 10, 200, int.MaxValue })
{
    sine.Period = lead.Period = p;
    foreach (var run in new Func<IList<double>, IList<double>>[] { sine.Execute, lead.Execute })
    {
        var y = run(prices);
        foreach (int shift in new[] { -1024, -920, 420, 1015 })
            Check(y.SequenceEqual(run(prices.Select(v => Math.ScaleB(v, shift)).ToArray())), "scale");
        Check(y.Skip(16).SequenceEqual(run(prices.Skip(1).ToArray()).Skip(15)), "history");
        var extreme = new double[] { double.Epsilon, double.MaxValue, -double.MaxValue, 0, 1, 100 };
        Check(run(extreme).All(double.IsFinite), "opposite extremes");
    }
}
// Fractional closes give wide integer accumulators during initialization.
// Run this regression under the runtime shipped with TSLab as well.
double[] closes = [52857, 52514.8, 51981, 52025.6, 51643.7, 51501.4, 51454.3, 50587.5];
sine.Period = lead.Period = 10;
Check(Math.Abs(sine.Execute(closes)[6] + 0.5543892963644677) < 1e-15, "wide sine conversion");
Check(Math.Abs(lead.Execute(closes)[3] - 0.9739430572309841) < 1e-15, "wide lead conversion");
Console.WriteLine($"Sine and LeadSine passed {checks} checks. Maximum absolute error {maxError:G8}.");
