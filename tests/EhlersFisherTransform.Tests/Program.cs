using TSLabIndicators;

var block = new EhlersFisherTransform();
Check(block.Period == 10 && !block.Alternate && !block.TriggerLine, "Defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
foreach (int n in new[] { -1, 0, 1 })
{
    block.Period = n;
    try { block.Execute([1, 2, 3]); throw new Exception("Period"); }
    catch (ArgumentOutOfRangeException) { }
}
var random = new Random(449);
double[] prices = Enumerable.Range(0, 601).Select(i =>
    i % 127 == 0 ? double.NaN : i % 67 < 18 ? 23.5 : Math.Round(random.NextDouble() * 200 - 80, 3)).ToArray();
double maxError = 0;
int comparisons = 0;
foreach (bool alt in new[] { false, true })
{
    block.Alternate = alt;
    foreach (int period in new[] { 2, 3, 10, 11, 20, 200, 257, 601, 602, int.MaxValue })
    {
        block.Period = period;
        foreach (var x in new[] { prices, new double[0], new[] { 1d, 2, 3, 4 },
            Enumerable.Repeat(50d, 15).Concat(new[] { 52d, 53, 49, 50, 48 }).ToArray(),
            Enumerable.Range(0, 350).Select(i => i < 80 ? (double)i : i < 170 ? 25 : 200 - i).ToArray() })
        {
            block.TriggerLine = false;
            var actual = block.Execute(x);
            var expected = Reference(x, period, alt);
            block.TriggerLine = true;
            var trigger = block.Execute(x);
            Check(actual.Count == x.Length && trigger.Count == x.Length, "Length");
            for (int i = 0; i < x.Length; ++i)
            {
                ++comparisons;
                var error = Math.Abs(actual[i] - expected[i]);
                if (!double.IsNaN(expected[i]))
                {
                    Check(error < 1e-10, $"Reference {alt} {period} {i} {error}");
                    maxError = Math.Max(maxError, error);
                }
                else Check(double.IsNaN(actual[i]), "Warm-up");
                double lag = i > 0 ? actual[i - 1] : alt ? 0 : double.NaN;
                Check(trigger[i].Equals(lag), "Signal");
            }
            foreach (var (line, signal) in new[] { (actual, false), (trigger, true) })
            {
                block.TriggerLine = signal;
                foreach (int size in new[] { 1, 2, 9, 10, 11, 89, 500 }.Where(i => i <= x.Length))
                    Check(line.Take(size).SequenceEqual(block.Execute(x[..size])), "Prefix");
                Check(line.SequenceEqual(block.Execute(x.Select(v => double.IsNaN(v) ? 0 : v).ToArray())), "NaN");
            }
        }
    }
    block.Period = 2;
    block.TriggerLine = false;
    double m = double.MaxValue;
    double[] path = [-1, 1, -1, 1, 1, 0, -1, 0, 1];
    var target = block.Execute(path);
    foreach (var s in new[] { m, double.Epsilon, 1e-200, 1e200 })
        Check(target.SequenceEqual(block.Execute(path.Select(p => p * s).ToArray())), "Rescale");
    Check(block.Execute(Enumerable.Repeat(m, 1000).ToArray()).Skip(1).All(v => v == 0), "Flat");
}
Console.WriteLine($"Fisher passed: {comparisons} values. Maximum absolute error {maxError:G6}.");

static double[] Reference(double[] source, int period, bool alt)
{
    var x = source.Select(v => double.IsNaN(v) ? 0m : (decimal)v).ToArray();
    var y = Enumerable.Repeat(alt ? 0d : double.NaN, x.Length).ToArray();
    decimal state = 0;
    double previous = 0;
    for (int i = alt ? period : period - 1; i < x.Length; ++i)
    {
        var window = x[(i - period + 1)..(i + 1)];
        decimal hi = window.Max(), lo = window.Min();
        decimal normalized = hi == lo ? 0 : (2 * x[i] - hi - lo) / (hi - lo);
        decimal alpha = alt ? 0.5m : 0.33m;
        state = Math.Clamp(alpha * normalized + (1 - alpha) * state, -0.999m, 0.999m);
        y[i] = (alt ? 0.25 : 0.5) * Math.Log((double)((1 + state) / (1 - state))) + 0.5 * previous;
        previous = y[i];
    }
    return y;
}

static void Check(bool success, string reason)
{
    if (!success) throw new Exception(reason);
}
