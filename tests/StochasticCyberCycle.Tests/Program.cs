using TSLabIndicators;

var handler = new StochasticCyberCycle();
if ((handler.Alpha, handler.Length, handler.Trigger) != (0.07, 8, false))
    throw new Exception("Defaults");

// Use full decimal series, the explicit four-price smoother and the two-lag
// equation. Storing six times the smoother and twelve times the cycle avoids
// a recurring decimal in the initial conditions.
static double[] Expected(double[] x, int length, decimal a, bool signal)
{
    var s = new decimal[x.Length];
    var c = new decimal[x.Length];
    var z = new decimal[x.Length];
    var result = Enumerable.Repeat(double.NaN, x.Length).ToArray();
    decimal r = 1 - a, gain = 2 * (1 - a / 2) * (1 - a / 2), last = 0;
    for (int i = 2; i < x.Length; i++)
    {
        if (i >= 3)
            s[i] = (decimal)x[i] + 2 * ((decimal)x[i - 1] + (decimal)x[i - 2]) + (decimal)x[i - 3];
        c[i] = i < 6
            ? 3 * ((decimal)x[i] - 2 * (decimal)x[i - 1] + (decimal)x[i - 2])
            : gain * (s[i] - 2 * s[i - 1] + s[i - 2]) + 2 * r * c[i - 1] - r * r * c[i - 2];
        if (i < length + 1) continue;
        var range = c[(i - length + 1)..(i + 1)];
        decimal lo = range.Min(), hi = range.Max();
        z[i] = hi > lo ? (c[i] - lo) / (hi - lo) : 0.5m;
        if (i < length + 4) continue;
        decimal main = 2 * ((z[i-3] + 2*z[i-2] + 3*z[i-1] + 4*z[i]) / 10 - 0.5m);
        if (!signal || i >= length + 5)
            result[i] = (double)(signal ? 0.96m * (last + 0.02m) : main);
        last = main;
    }
    return result;
}

int checks = 0;
double worst = 0;
double[] Check(double[] x, int length, double a, bool signal)
{
    var block = new StochasticCyberCycle { Length = length, Alpha = a, Trigger = signal };
    var y = block.Execute(x).ToArray();
    var expected = Expected(x, length, (decimal)a, signal);
    if (y.Length != x.Length) throw new Exception("Length");
    for (int i = 0; i < y.Length; i++)
    {
        checks++;
        if (double.IsNaN(y[i]) && double.IsNaN(expected[i])) continue;
        double e = Math.Abs(y[i] - expected[i]);
        if (!(e < 1e-9) || Math.Abs(y[i]) > 1)
            throw new Exception($"n={length} a={a} trigger={signal} i={i}: {y[i]:R} vs {expected[i]:R}");
        worst = Math.Max(worst, e);
    }
    return y;
}

var random = new Random(248);
var values = Enumerable.Range(0, 620).Select(j => 2400 + random.Next(-30000,30000) / 128d).ToArray();
foreach (bool signal in new[] { false, true })
{
    foreach (int period in Enumerable.Range(1, 20))
        foreach (double a in new[] { 0, .01, .07, .12345, .5, .99, 1 })
            Check(values, period, a, signal);
    foreach (int step in Enumerable.Range(0, 101))
        Check(values, 8, step / 100d, signal);
    var block = new StochasticCyberCycle { Trigger = signal };
    var full = block.Execute(values);
    var changed = values.Select(x => 2 * x + 50000).ToArray();
    if (!block.Execute(changed).SequenceEqual(full)) throw new Exception("Translation and scale");
    foreach (int length in Enumerable.Range(0, 30).Concat(new[] { 100, 330, 619 }))
        if (!block.Execute(values[..length]).SequenceEqual(full.Take(length))) throw new Exception("Prefix");
    foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var gap = values.ToArray();
        gap[50] = bad;
        var after = block.Execute(gap);
        if (!double.IsNaN(after[50]) || !after.Take(50).SequenceEqual(full.Take(50)) ||
            !after.Skip(51).SequenceEqual(block.Execute(values[51..]))) throw new Exception("Gap");
    }
    foreach (var x in new[] { Enumerable.Repeat(70000d, 250).ToArray(),
        Enumerable.Range(0,250).Select(j => 3000d + 2*j).ToArray() })
    {
        var line = Check(x, 8, .07, signal);
        if (line.Skip(signal ? 13 : 12).Any(y => Math.Abs(y - (signal ? .0192 : 0)) > 1e-15))
            throw new Exception("Flat cycle");
    }
    var large = Enumerable.Range(0, 320).Select(k => k < 25 ? 0d : k % 5 == 0 ? double.MaxValue : -double.MaxValue).ToArray();
    if (block.Execute(large).Skip(13).Any(y => !double.IsFinite(y) || Math.Abs(y)>1))
        throw new Exception("Large finite values");
    foreach (double value in new[] { Math.BitIncrement(1d), Math.BitDecrement(1d) })
    {
        var x = Enumerable.Repeat(1d, 42).ToArray();
        x[40] = value;
        var line = block.Execute(x);
        if (Math.Sign(line[signal ? 41 : 40] - (signal ? .0192 : 0)) != Math.Sign(value - 1))
            throw new Exception("First change after a flat range");
    }
    double tick = 0;
    for (int i = 0; i <= 200; i++)
    {
        block.Alpha = tick;
        var current = block.Execute(values);
        block.Alpha = (100 - Math.Abs(100 - i)) / 100d;
        if (!current.SequenceEqual(block.Execute(values))) throw new Exception("Step drift");
        tick += i < 100 ? .01 : -.01;
    }
}
foreach (double a in new[] { -.01, 1.01, double.PositiveInfinity, double.NaN })
{
    try { new StochasticCyberCycle { Alpha = a }.Execute(values); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid alpha");
}
foreach (int n in new[] { -1, 0, 21, int.MaxValue })
{
    try { new StochasticCyberCycle { Length = n }.Execute(values); }
    catch (ArgumentOutOfRangeException) { continue; }
    throw new Exception("Invalid period");
}
Console.WriteLine($"Stochastic Cyber Cycle passed {checks} decimal comparisons, maximum difference {worst:R}.");
