using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var defaults = new MovingAverageEnvelope();
if (defaults.Period != 14 || defaults.K != 10 || defaults.ShowLowBand)
    throw new Exception("Defaults");

int checks = 0;
void Check(double[] values, int period, int k, bool lower, bool prefixes = false)
{
    var ind = new MovingAverageEnvelope { Period = period, K = k, ShowLowBand = lower };
    var original = (double[])values.Clone();
    var actual = ind.Execute(Prices.Create(values));
    if (actual.Count != values.Length || !original.SequenceEqual(values))
        throw new Exception("Length or input changed");
    for (int i = 0; i < values.Length; ++i)
    {
        int begin = Math.Max(0, i - period + 1);
        var window = original[begin..(i + 1)];
        double expected = window.All(double.IsFinite)
            ? (double)(window.Average(x => (decimal)x) * (1000m + (lower ? -k : k)) / 1000m)
            : double.NaN;
        if (double.IsNaN(expected) ? !double.IsNaN(actual[i])
            : !double.IsFinite(actual[i]) || Math.Abs(expected - actual[i]) > 1e-12 * Math.Max(1, Math.Abs(expected)))
            throw new Exception($"Bar {i}, period {period}, K={k}, lower={lower}: {actual[i]:R} vs {expected:R}");
        if (prefixes && !actual[i].Equals(ind.Execute(Prices.Create(values[..(i + 1)]))[^1]))
            throw new Exception("Changed after appending bars");
        ++checks;
    }
}

Check([], 14, 10, false);
Check([100], 14, 10, true);
Check([1e16, 1, 1, 1, -1e16, 0, 0, 0], 2, 10, true);
Check([1e16, 1, -1e16, 1, 2, 3], 3, 10, false);
var prices = Enumerable.Range(0, 220).Select(i => Math.Round(Math.Sin(i) * 102.328 + 55, 6)).ToArray();
var gaps = (double[])prices.Clone();
gaps[22] = gaps[111] = double.NaN;
gaps[110] = double.PositiveInfinity;
gaps[167] = double.NegativeInfinity;
double[]? real = null;
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    real = data.RootElement.GetProperty("Src").EnumerateArray().Select(x => x.GetProperty("close").GetDouble()).ToArray();
    if (real.Length < 20) throw new Exception("Insufficient data");
}
foreach (int p in Enumerable.Range(2, 19))
foreach (int k in new[] { 0, 1, 2, 3, 10, 500, 999, 1000 })
foreach (bool lower in new[] { false, true })
{
    Check([0, 0, 0, 100, 100, 100, 100, 100], p, k, lower);
    Check(prices, p, k, lower);
    Check(gaps, p, k, lower, k == 10);
    if (real != null) Check(real, p, k, lower);
}
Console.WriteLine($"MovingAverageEnvelope passed {checks} values, real bars {real?.Length ?? 0}.");

public class Prices : DispatchProxy
{
    public double[] Data = null!;
    public static ISecurity Create(double[] c)
    {
        var sec = DispatchProxy.Create<ISecurity, Prices>();
        ((Prices)(object)sec).Data = c;
        return sec;
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_ClosePrices" ? Data : throw new NotImplementedException(method?.Name);
}
