using TSLabIndicators;

int checks = 0;
var handler = new RSX();
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}
Check(handler.Length == 14, "default");
IList<double> Run(double[] prices, int period = 14)
{
    handler.Length = period;
    var output = handler.Execute(prices);
    Check(output.Count == prices.Length, "length");
    return output;
}
void Compare(IList<double> actual, IList<double> expected, string title, double eps = 1e-8)
{
    Check(actual.Count == expected.Count, title);
    for (int i = 0; i < actual.Count; i++)
        Check(actual[i].Equals(expected[i]) || Math.Abs(actual[i] - expected[i]) <= eps,
            $"{title} [{i}] {actual[i]:R} vs {expected[i]:R}");
}

// Independent check by direct convolution. H is the transfer function
// of one EMA. Expand (1.5 H - 0.5 H^2)^3 into H^3 through H^6.
double[] Reference(double[] prices, int period)
{
    double a = 3.0 / (period + 2);
    var weights = new double[prices.Length];
    for (int k = 0; k < weights.Length; k++)
    {
        double h3 = a * a * a * Math.Pow(1 - a, k) * (k + 2) * (k + 1) / 2;
        double h4 = h3 * a * (k + 3) / 3;
        double h5 = h4 * a * (k + 4) / 4;
        double h6 = h5 * a * (k + 5) / 5;
        weights[k] = (27 * h3 - 27 * h4 + 9 * h5 - h6) / 8;
    }
    var result = Enumerable.Repeat(50d, prices.Length).ToArray();
    for (int i = Math.Max(5, period - 1); i < result.Length; i++)
    {
        double net = 0, gross = 0;
        for (int j = 1; j <= i; j++)
        {
            double diff = prices[j] - prices[j - 1];
            net += diff * weights[i - j];
            gross += Math.Abs(diff) * weights[i - j];
        }
        if (gross > 0) result[i] = Math.Clamp(50 + 50 * (net / gross), 0, 100);
    }
    return result;
}

// BTCUSDT M1, Bybit, 2026-12-10, 14:30-18:01.
double[] real =
[
    48516.3, 48495.3, 48415.2, 48182.4, 48149.5, 48207.5, 48091.7, 48118.8,
    48207.2, 48116.1, 48196.2, 48184.5, 48258.3, 48205, 48128.6, 48219.9,
    48141.8, 48075.7, 47985.5, 48123.9, 48148.8, 48209.6, 48164.7, 48163.3,
    48127.9, 48219.8, 48239.1, 48136.7, 47940.7, 47858.5, 47912.2, 47629.1,
    47541.8, 47501.5, 47611.4, 47576.4, 47461.5, 47436.3, 47455.9, 47630.5,
    47625.8, 47761.5, 47856.2, 47973.7, 47872.3, 47782.6, 47973.9, 47846.5,
    47739.1, 47733.7, 47762.5, 47724.3, 47736.5, 47564.7, 47529.1, 47537.8,
    47516.7, 47461.9, 47535.2, 47575, 47543.1, 47396, 47291.9, 47346.5,
    47358.8, 47421.4, 47578.7, 47606.4, 47561.2, 47606.9, 47635.5, 47632,
    47617.9, 47623.1, 47692.7, 47739.4, 47565.3, 47465.4, 47495.7, 47509.6,
    47467.9, 47441.3, 47534.5, 47501.2, 47437.3, 47460, 47399.9, 47372.9,
    47200, 47221.2, 47263.7, 47245, 47285.4, 47350, 47274.3, 47312.7,
    47389.6, 47394.1, 47357.2, 47306.3, 47369.4, 47418.4, 47410.2, 47449,
    47455.2, 47447, 47526, 47495.8, 47521.8, 47574.6, 47556.7, 47557.6,
    47520.4, 47489.3, 47491.8, 47594.8, 47553.5, 47545.3, 47563.5, 47583.3,
    47565, 47585.1, 47583.1, 47627.9, 47588.3, 47521.9, 47474.3, 47508.9,
    47488, 47563.3, 47584.1, 47447.3, 47433, 47523, 47544.8, 47606,
    47627.8, 47639.9, 47628, 47620.7, 47574, 47599.7, 47604.2, 47668.1,
    47704.7, 47663, 47604.7, 47601.3, 47534.4, 47566.6, 47652.1, 47699.5,
    47682.7, 47649.1, 47652.9, 47645, 47612.3, 47619.4, 47581.5, 47529.1,
    47573.3, 47551.3, 47461.8, 47461.2, 47543.7, 47577.8, 47639.9, 47675,
    47676.1, 47640.8, 47592.8, 47570, 47633.7, 47646, 47687.2, 47643.6,
    47659.2, 47667.9, 47601.1, 47633.7, 47604.4, 47667.2, 47633.5, 47577.1,
    47594.1, 47548.6, 47518.4, 47523, 47492.4, 47529.2, 47558, 47531.2,
    47553.9, 47616.6, 47608.3, 47642.3, 47569.3, 47522.4, 47525.6, 47512.1,
    47552.5, 47541.5, 47569.2, 47570.4, 47571.2, 47502.8, 47557.9, 47547.8,
    47537.5, 47487, 47483.9, 47519.5,
];
for (int p = 1; p <= 60; p++)
{
    int first = Math.Max(5, p - 1);
    var expected = Reference(real, p);
    var original = real.ToArray();
    var values = Run(real, p);
    Compare(values, expected, $"M1 period {p}");
    Check(original.SequenceEqual(real), "input left intact");
    Check(values.All(x => x is >= 0 and <= 100), "bounds");
    Check(Run(Enumerable.Range(0, 240).Select(i => (double)i).ToArray(), p)
        .Select((v, i) => v == (i < first ? 50 : 100)).All(x => x), "rising");
    Check(Run(Enumerable.Range(0, 240).Select(i => -(double)i).ToArray(), p)
        .Select((v, i) => v == (i < first ? 50 : 0)).All(x => x), "falling");
    Compare(Run(real.Select(v => v * 1e-190).ToArray(), p), expected, "small units");
    Compare(Run(real.Select(v => v * 1e302).ToArray(), p), expected, "large units");
    var flat = new double[100 + p];
    Check(Run(flat, p).All(x => x == 50), "no movement");
    foreach (int i in new[] {first, 2 * first, 260, 261})
    {
        var jump = Enumerable.Repeat(100d, i).Concat(Enumerable.Repeat(101d, 70)).ToArray();
        Check(Run(jump, p)[i] == 100, "first move after flat history");
        Compare(Run(jump, p), Reference(jump, p), "impulse");
    }
}
for (int n = 0; n <= 63; n++)
    Compare(Run(real[..n]), Reference(real[..n], 14), "short input");
foreach (int p in new[] {1, 2, 14, 50, 60})
{
    var expected = Run(real, p);
    for (int n = 1; n <= real.Length; n++)
        Compare(Run(real[..n], p), expected.Take(n).ToArray(), "prefix", 0);
    foreach (var gap in new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity})
    {
        double[] x = [gap, .. real, gap, gap, .. real, gap];
        double[] y = [double.NaN, .. expected, double.NaN, double.NaN, .. expected, double.NaN];
        Compare(Run(x, p), y, "gap", 0);
    }
    var tiny = Enumerable.Range(0, 100).Select(i => i * double.Epsilon).ToArray();
    Check(Run(tiny, p)[^1] == 100, "subnormal");
    var huge = Enumerable.Range(0, 97).Select(i => (i % 2 == 0 ? 1d : -1d)).ToArray();
    Compare(Run(huge.Select(x => x * double.MaxValue).ToArray(), p), Run(huge, p), "overflow");
    double[] pause = [.. real, .. Enumerable.Repeat(real[^1], 50000)];
    Check(Run(pause, p).TakeLast(10000).All(v => v == 50), $"long pause {p}");
}
Compare(Run(real, int.MinValue), Run(real, 1), "min clamp");
Compare(Run(real, int.MaxValue), Run(real, 60), "max clamp");
Console.WriteLine($"RSX: {checks} checks passed.");
