using TSLabIndicators;

int checks = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new InvalidOperationException(why);
    checks++;
}
void Compare(IList<double> left, IList<double> right, string why, double tolerance = 1e-10)
{
    Check(left.Count == right.Count, why);
    for (int i = 0; i < left.Count; ++i)
        Check(left[i].Equals(right[i]) || Math.Abs(left[i] - right[i]) <= tolerance, why + " at " + i);
}

// Independent gain/loss averages, then the expanded six-EMA polynomial.
double[] Expected(double[] x, int n, int t, double v, bool cut)
{
    var y = new double[x.Length];
    var levels = new double[6];
    double up = 0, down = 0, a = 2d / (n + 1), b = 4d / (Math.Max(t, 1) + 3);
    int start = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        if (!double.IsFinite(x[i]))
        {
            start = i + 1;
            y[i] = double.NaN;
            continue;
        }
        if (i == start)
        {
            up = down = 0;
            Array.Fill(levels, 50.0);
        }
        else if (cut)
        {
            up = down = 0;
            for (int j = Math.Max(start, i - n); j < i; ++j)
            {
                double d = x[j + 1] - x[j];
                up += Math.Max(0, d);
                down += Math.Max(0, -d);
            }
        }
        else
        {
            double d = x[i] - x[i - 1];
            up = (1 - a) * up + a * Math.Max(0, d);
            down = (1 - a) * down + a * Math.Max(0, -d);
        }
        double rsi = up + down == 0 ? 50 : 100 * up / (up + down);
        if (t <= 1) { y[i] = rsi; continue; }
        for (int j = 0; j < levels.Length; ++j)
            rsi = levels[j] = b * rsi + (1 - b) * levels[j];
        double w = v + 1;
        y[i] = w*w*w*levels[2] - 3*v*w*w*levels[3] + 3*v*v*w*levels[4] - v*v*v*levels[5];
    }
    return y;
}

var h = new T3RSI();
Check(h.RSI_Period == 8 && h.T3_Period == 3 && h.T3_Hot == .618 && !h.CutlersRSI, "defaults");
var samples = Enumerable.Range(0, 330).Select(i => 43 + Math.Sin(i * .228) + Math.Cos(i * .078)
    - .07 * (i % 7) + (i % 29 == 0 ? .7 : 0)).ToArray();
samples[80] = double.NaN;
samples[274] = double.PositiveInfinity;
samples[275] = double.NegativeInfinity;
foreach (bool cut in new[] { false, true })
{
    h = new T3RSI { CutlersRSI = cut };
    Check(h.Execute(Array.Empty<double>()).Count == 0, "empty");
    var full = h.Execute(samples);
    foreach (int count in new[] { 1, 2, 7, 8, 9, 80, 81, 82, 83, 277, 300, 329 })
        Compare(h.Execute(samples[..count]), full.Take(count).ToArray(), "no future prices", 0);
    Compare(h.Execute(samples[81..]), full.Skip(81).ToArray(), "restart", 0);
    var flat = Enumerable.Repeat(18d, 5000).ToArray();
    Compare(h.Execute(flat), Enumerable.Repeat(50d, flat.Length).ToArray(), "flat", 0);
    foreach (int n in Enumerable.Range(2, 29))
    foreach (int t in Enumerable.Range(0, 21))
    foreach (double v in new[] { 0, .618, 1 })
    {
        h.RSI_Period = n;
        h.T3_Period = t;
        h.T3_Hot = v;
        Compare(h.Execute(samples), Expected(samples, n, t, v, cut), "independent calculation");
    }
    h = new T3RSI { CutlersRSI = cut };
    foreach (int direction in new[] { -1, 1 })
    {
        h.T3_Hot = direction < 0 ? 1 : 0;
        for (int step = 0; step <= 10; ++step)
        {
            var direct = new T3RSI { CutlersRSI = cut, T3_Hot = (direction > 0 ? step : 10 - step) / 10.0 };
            Compare(h.Execute(samples), direct.Execute(samples), "panel step", 0);
            h.T3_Hot += direction * .1;
        }
    }
    h.T3_Hot = .61825;
    Compare(h.Execute(samples), Expected(samples, 8, 3, .61825, cut), "between ticks");
    var x = new[] { 1.0, -1, 1, 0, 1, 0, -1, 1 };
    foreach (double scale in new[] { 1e308, 1e-305 })
        Compare(h.Execute(x.Select(v => v * scale).ToArray()), h.Execute(x), "scale");
    h.T3_Period = 1;
    var bypass = h.Execute(samples);
    h.T3_Period = 0;
    Compare(h.Execute(samples), bypass, "zero and one bypass", 0);
    var sustained = new[] { 4d }.Concat(Enumerable.Repeat(7d, 5000)).ToArray();
    var stable = h.Execute(sustained);
    Check(stable[8] == 100 && stable[9] == (cut ? 50 : 100) && stable[^1] == (cut ? 50 : 100), "expired move");
    h.T3_Period = 3;
    h.T3_Hot = 1;
    Check(h.Execute(new[] { 0d, 1, 2, 3, 4 }).Max() > 100, "do not clip T3");
}

h = new T3RSI { RSI_Period = 5, T3_Period = 1 };
Check(h.Execute(new[] { 10d, 13, 11, 11, 11 })[^1] == 50, "equal gain and loss");
h.CutlersRSI = true;
h.RSI_Period = 2;
foreach (double last in new[] { Math.BitDecrement(1d), 1, Math.BitIncrement(1d) })
{
    double actual = h.Execute(new[] { 1d, 1.25, last })[^1];
    Check(Math.Sign(actual - 50) == Math.Sign(last - 1), "Cutler midpoint");
}
foreach (int t in Enumerable.Range(1, 8))
{
    var old = new DynamicZoneRSI { rsiPeriod = 8, T3period = t, Output = 0 };
    Compare(new T3RSI { T3_Period = t }.Execute(samples), old.Execute(samples), "dynamic zone line", 0);
}
foreach (int t in new[] { 5, 6, 11, 20 })
{
    var rsi = new T3RSI { T3_Period = 1 }.Execute(samples);
    var smoother = new TillsonT3 { T3Period = t, T3Hot = .618, T3Original = false };
    Compare(new T3RSI { T3_Period = t }.Execute(samples), smoother.Execute(rsi), "Tillson fast", 0);
}
foreach (var bad in new[] { new T3RSI { T3_Hot = double.NaN }, new T3RSI { T3_Hot = -.00001 },
    new T3RSI { T3_Hot = 1.00001 }, new T3RSI { T3_Period = -1 }, new T3RSI { T3_Period = 21 },
    new T3RSI { RSI_Period = 1 }, new T3RSI { RSI_Period = 31 } })
{
    try { bad.Execute(samples); throw new Exception("invalid setting accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Console.WriteLine($"T3 RSI: {checks} checks passed");
