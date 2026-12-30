using TSLabIndicators;

int checks = 0;
void Require(bool ok, string error)
{
    ++checks;
    if (!ok) throw new InvalidOperationException(error);
}
void Equal(IList<double> actual, IList<double> expected, double tolerance = 0)
{
    Require(actual.Count == expected.Count, "length");
    for (int i = 0; i < actual.Count; i++)
        Require(actual[i].Equals(expected[i]) || Math.Abs(actual[i] - expected[i]) <= tolerance,
            $"bar {i}: expected {expected[i]:R}, got {actual[i]:R}");
}

// Independent direct weights on the individual changes. A direction reversal
// uses the running high or low and a strict two-step drawdown or rebound.
double[] Rsi(double[] x, int period)
{
    var y = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
    {
        double up = 0, total = 0;
        for (int j = 1; j <= i; ++j)
        {
            double diff = (x[j] - x[j - 1]) * Math.Pow((period - 1.0) / (period + 1), i - j);
            total += Math.Abs(diff);
            up += Math.Max(0, diff);
        }
        y[i] = total == 0 ? 50 : 100 * up / total;
    }
    return y;
}
double[] Track(double[] r, int step)
{
    var y = new double[r.Length];
    int direction = 0;
    double extreme = 50;
    for (int i = 0; i < r.Length; ++i)
    {
        double threshold = direction == 0 ? step : 2 * step;
        if (direction <= 0 && r[i] > extreme + threshold) direction = 1;
        else if (direction >= 0 && r[i] < extreme - threshold) direction = -1;
        if (direction > 0) extreme = Math.Max(extreme, r[i]);
        if (direction < 0) extreme = Math.Min(extreme, r[i]);
        y[i] = extreme - direction * step;
    }
    return y;
}
double[] Cutler(double[] prices, int n)
{
    // Independent form: net change / total distance travelled.
    var result = Enumerable.Repeat(50d, prices.Length).ToArray();
    for (int i = n; i < prices.Length; i++)
    {
        double path = 0;
        for (int j = i; j > i - n; --j) path += Math.Abs(prices[j] - prices[j - 1]);
        if (path > 0) result[i] += 50 * (prices[i] - prices[i - n]) / path;
    }
    return result;
}
double[] Cross(IList<double> r, IList<double> l)
{
    var y = new double[r.Count];
    for (int i = 1; i < y.Length; ++i)
    {
        if (r[i - 1] < l[i - 1] && r[i] > l[i]) y[i] = 1;
        if (r[i - 1] > l[i - 1] && r[i] < l[i]) y[i] = -1;
    }
    return y;
}

var defaults = new StepRSICross();
Require(defaults.RSIperiod == 14 &&
    defaults.StepSize == 5 && defaults.Smooth == 1 && !defaults.GetSignals &&
    !defaults.StepRSIfast && !defaults.Mode1, "defaults");
var random = new Random(235);
double[] prices = Enumerable.Range(0, 210).Select(i => 10 + Math.Sin(i * 0.1) + random.NextDouble()).ToArray();
var copy = prices.ToArray();
foreach (bool window in new[] { false, true })
{
    foreach (bool signals in new[] { false, true })
    foreach (bool smooth in new[] { false, true })
    {
        var h = new StepRSICross { Mode1 = window, GetSignals = signals, StepRSIfast = smooth };
        Equal(h.Execute([]), []);
        Equal(h.Execute([1]), [signals ? 0 : 50]);
        Equal(h.Execute(Enumerable.Repeat(4d, 500).ToArray()), Enumerable.Repeat(signals ? 0d : 50d, 500).ToArray());
        var full = h.Execute(prices);
        foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Equal(h.Execute([..prices, gap, gap, ..prices]), [..full, double.NaN, double.NaN, ..full]);
        for (int i = 1; i < prices.Length; ++i) Equal(h.Execute(prices[..i]), full.Take(i).ToArray());
        var extreme = Enumerable.Range(0, 300).Select(i => i % 2 == 0 ? 1d : -1d).ToArray();
        foreach (double factor in new[] { double.MaxValue, double.Epsilon, 1e-250, 1e290 })
            Equal(h.Execute(extreme.Select(v => factor * v).ToArray()), h.Execute(extreme), 1e-10);
        Equal([h.Execute([..prices, ..Enumerable.Repeat(prices[^1], 5000)])[5209]],
            [signals ? 0 : h.Execute([..prices, ..Enumerable.Repeat(prices[^1], 5000)])[5208]], 1e-8);
    }

    for (int n = 5; n <= 30; ++n)
    {
        var raw = window ? Cutler(prices, n) : Rsi(prices, n);
        for (int len = 1; len <= 20; ++len)
        {
            var h = new StepRSICross { Mode1 = window, RSIperiod = n, Smooth = len, StepRSIfast = true };
            var smooth = new JMA { Length = len, Phase = 100 }.Execute(raw);
            var actual = h.Execute(prices);
            Equal(actual, smooth, 1e-9);
            if (!window) Equal(actual, new StepRSI { RSIperiod = n, Smooth = len }.Execute(prices));
            for (int step = 1; step <= 20; ++step)
            {
                h.StepSize = step;
                h.StepRSIfast = h.GetSignals = false;
                var line = Track(raw, step);
                var actualLine = h.Execute(prices);
                Equal(actualLine, line, 1e-10);
                h.GetSignals = true;
                h.StepRSIfast = (step % 2 == 0);
                Equal(h.Execute(prices), Cross(smooth, line));
            }
        }
    }
}
Equal(prices, copy);
var cut = new StepRSICross { Mode1 = true, RSIperiod = 5, StepRSIfast = true };
Equal(cut.Execute([1, 2, 3, 4, 5, 6, 6, 6, 6, 6, 6]), [50, 50, 50, 50, 50, 100, 100, 100, 100, 100, 50]);
// At bar 5 RSI = 100 and level = 95. At bar 6, a down move of 1
// against the remaining gain of 19 gives exactly 95, breaking the cross.
double[] Tie(double last) => [0, 1, 20, 20, 20, 20, last, last - 1];
cut.GetSignals = true;
Equal(cut.Execute(Tie(19)), new double[8]);
Require(cut.Execute(Tie(Math.BitDecrement(19d)))[6] == -1, "below");
Require(cut.Execute(Tie(Math.BitIncrement(19d)))[6] == 0, "above");
var inverse = Tie(19).Select(x => -x).ToArray();
Equal(cut.Execute(inverse), new double[8]);
inverse[6] = Math.BitIncrement(-19d);
Require(cut.Execute(inverse)[6] == 1, "up");
Console.WriteLine($"Step RSI Crossovers: {checks} checks passed.");
