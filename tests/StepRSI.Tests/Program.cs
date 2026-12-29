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
var plain = new StepRSI();
var fast = new StepRSI { StepRSIfast = true };
var slow = new StepRSI { StepRSIslow = true };
var both = new StepRSI { StepRSIfast = true, StepRSIslow = true };
Require(plain.RSIperiod == 14 && plain.Smooth == 3 && plain.StepSizeFast == 5 &&
    plain.StepSizeSlow == 15 && !plain.StepRSIfast && !plain.StepRSIslow, "defaults");
foreach (var obj in new[] { plain, fast, slow, both })
{
    Equal(obj.Execute([]), []);
    Equal(obj.Execute([1]), [50]);
    Equal(obj.Execute(Enumerable.Repeat(100d, 500).ToArray()), Enumerable.Repeat(50d, 500).ToArray(), 1e-12);
    Equal(obj.Execute([1, 1, double.NaN, 2, double.PositiveInfinity, 4, double.NegativeInfinity]),
        [50, 50, double.NaN, 50, double.NaN, 50, double.NaN]);
    Equal(obj.Execute([double.MaxValue, -double.MaxValue, double.MaxValue]), obj.Execute([1, -1, 1]), 1e-12);
    Equal(obj.Execute([0, double.Epsilon, 0]), obj.Execute([0, 1, 0]));
    Equal(obj.Execute([0, Math.BitIncrement(0), Math.BitDecrement(0)]), obj.Execute([0, 1, -1]));
}
Equal(fast.Execute([10, 11, 10, 9, 10]), [50, 95, 51.42857142857143, 33.692699490662136, 45.50761421319797], 1e-12);
Equal(slow.Execute([10, 11, 10, 9, 10]), [50, 85, 61.42857142857143, 43.692699490662136, 43.692699490662136], 1e-12);
var pause = new[] { 1d, 2 }.Concat(Enumerable.Repeat(2d, 5000)).Append(1d).ToArray();
Require(fast.Execute(pause)[^2] == 95 && fast.Execute(pause)[^1] == 5, "long pause");
var rng = new Random(234);
var series = Enumerable.Range(0, 314).Select(i => 80 + Math.Sin(i * 0.06) + rng.NextDouble()).ToArray();
var copy = series.ToArray();
foreach (var obj in new[] { plain, fast, slow, both })
{
    var full = obj.Execute(series);
    for (int i = 1; i < series.Length; ++i) Equal(obj.Execute(series[..i]), full.Take(i).ToArray());
    Equal(obj.Execute([..series, double.NaN, ..series]), [..full, double.NaN, ..full]);
}
Equal(both.Execute(series), fast.Execute(series));
for (int n = 5; n <= 30; n++)
{
    var r = Rsi(series, n);
    for (int s = 5; s <= 30; ++s)
    {
        var expected = Track(r, s);
        if (s <= 20) Equal(new StepRSI { RSIperiod = n, StepRSIfast = true, StepSizeFast = s }.Execute(series), expected, 1e-10);
        if (s >= 10) Equal(new StepRSI { RSIperiod = n, StepRSIslow = true, StepSizeSlow = s }.Execute(series), expected, 1e-10);
    }
    for (int length = 1; length <= 20; ++length)
    {
        var result = new StepRSI { RSIperiod = n, Smooth = length }.Execute(series);
        Equal(result, new JMA { Length = length, Phase = 100 }.Execute(r), 1e-9);
        Equal(result.Take(length + 60).ToArray(), r[..(length + 60)], 1e-10);
    }
}
Equal(series, copy);
Console.WriteLine($"Step RSI: {checks} checks passed.");
