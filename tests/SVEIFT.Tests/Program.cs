using TSLabIndicators;

int checks = 0;
var block = new SVEIFT();
void Check(bool valid, string message)
{
    if (!valid) throw new Exception(message);
    checks++;
}

IList<double> Run(double[] input, int rsi = 4, int smooth = 4)
{
    block.RSI_Period = rsi;
    block.MA_Period = smooth;
    var output = block.Execute(input);
    Check(output.Count == input.Length, "length");
    return output;
}

void Compare(IList<double> actual, IList<double> expected, string message, double tolerance = 2e-11)
{
    Check(actual.Count == expected.Count, message);
    for (int i = 0; i < actual.Count; i++)
    {
        if (!actual[i].Equals(expected[i]) && !(Math.Abs(actual[i] - expected[i]) <= tolerance))
            throw new Exception($"{message} at {i}: {actual[i]:R} vs {expected[i]:R}");
        checks++;
    }
}

// Separate two-bar filters on successive changes, followed by direct
// sums over all earlier gains/losses. No expanded kernel or RSI recursion.
double[] Reference(double[] prices, int n, int m)
{
    var changes = new double[prices.Length];
    for (int i = 1; i < changes.Length; i++) changes[i] = prices[i] - prices[i - 1];
    var delta = new double[prices.Length];
    foreach (int weight in new[] {5, 4, 3, 2, 1, 1, 1, 1, 1, 1})
    {
        for (int i = changes.Length - 1; i > 0; i--)
        {
            changes[i] = (2 * changes[i] + changes[i - 1]) / 3;
            delta[i] += changes[i] * weight / 20;
        }
    }

    var x = new double[prices.Length];
    for (int i = 1; i < x.Length; i++)
    {
        double g = 0, l = 0, w = 1;
        for (int k = i; k > 0; k--, w *= (n - 1.0) / (n + 1))
        {
            if (delta[k] > 0) g += delta[k] * w;
            else l -= delta[k] * w;
        }
        x[i] = g + l == 0 ? 0 : (100 * g / (g + l) - 50) / 10;
    }
    double[] Average(double[] a)
    {
        var result = new double[a.Length];
        double sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            sum += a[i];
            result[i] = i < m ? sum / (i + 1) : (2 * a[i] + (m - 1) * result[i - 1]) / (m + 1);
        }
        return result;
    }
    var ema = Average(x);
    var again = Average(ema);
    for (int i = 0; i < x.Length; i++) x[i] = 100 / (1 + Math.Exp(2 * (again[i] - 2 * ema[i])));
    return x;
}

// BTCUSDT M1, Bybit, 2026-12-10, 16:40–20:39 UTC.
double[] real =
[
    48037.1, 47930.2, 48008.8, 48069.8, 48045.5, 48118, 48136.9, 48064.7,
    48101.6, 48000.2, 47968.8, 47995.8, 48043.6, 48059.3, 48060.9, 48072.4,
    48074.1, 48177, 48153.1, 48120.7, 48151, 48169.3, 48154.6, 48290.4,
    48327.1, 48221.8, 48144, 48264, 48299.4, 48211.8, 48207.8, 48167.7,
    48182.5, 48237, 48205, 48234.8, 48206.1, 48208.8, 48234.5, 48330.9,
    48386.8, 48338.5, 48326.6, 48395.7, 48344, 48360, 48278.7, 48317.6,
    48314.1, 48338, 48516.3, 48495.3, 48415.2, 48182.4, 48149.5, 48207.5,
    48091.7, 48118.8, 48207.2, 48116.1, 48196.2, 48184.5, 48258.3, 48205,
    48128.6, 48219.9, 48141.8, 48075.7, 47985.5, 48123.9, 48148.8, 48209.6,
    48164.7, 48163.3, 48127.9, 48219.8, 48239.1, 48136.7, 47940.7, 47858.5,
    47912.2, 47629.1, 47541.8, 47501.5, 47611.4, 47576.4, 47461.5, 47436.3,
    47455.9, 47630.5, 47625.8, 47761.5, 47856.2, 47973.7, 47872.3, 47782.6,
    47973.9, 47846.5, 47739.1, 47733.7, 47762.5, 47724.3, 47736.5, 47564.7,
    47529.1, 47537.8, 47516.7, 47461.9, 47535.2, 47575, 47543.1, 47396,
    47291.9, 47346.5, 47358.8, 47421.4, 47578.7, 47606.4, 47561.2, 47606.9,
    47635.5, 47632, 47617.9, 47623.1, 47692.7, 47739.4, 47565.3, 47465.4,
    47495.7, 47509.6, 47467.9, 47441.3, 47534.5, 47501.2, 47437.3, 47460,
    47399.9, 47372.9, 47200, 47221.2, 47263.7, 47245, 47285.4, 47350,
    47274.3, 47312.7, 47389.6, 47394.1, 47357.2, 47306.3, 47369.4, 47418.4,
    47410.2, 47449, 47455.2, 47447, 47526, 47495.8, 47521.8, 47574.6,
    47556.7, 47557.6, 47520.4, 47489.3, 47491.8, 47594.8, 47553.5, 47545.3,
    47563.5, 47583.3, 47565, 47585.1, 47583.1, 47627.9, 47588.3, 47521.9,
    47474.3, 47508.9, 47488, 47563.3, 47584.1, 47447.3, 47433, 47523,
    47544.8, 47606, 47627.8, 47639.9, 47628, 47620.7, 47574, 47599.7,
    47604.2, 47668.1, 47704.7, 47663, 47604.7, 47601.3, 47534.4, 47566.6,
    47652.1, 47699.5, 47682.7, 47649.1, 47652.9, 47645, 47612.3, 47619.4,
    47581.5, 47529.1, 47573.3, 47551.3, 47461.8, 47461.2, 47543.7, 47577.8,
    47639.9, 47675, 47676.1, 47640.8, 47592.8, 47570, 47633.7, 47646,
    47687.2, 47643.6, 47659.2, 47667.9, 47601.1, 47633.7, 47604.4, 47667.2,
    47633.5, 47577.1, 47594.1, 47548.6, 47518.4, 47523, 47492.4, 47529.2,
];
Check(block.RSI_Period == 4 && block.MA_Period == 4, "defaults");
Check(Run([]).Count == 0, "empty input");
foreach (double price in new[] {-41.7, 0, 100, double.Epsilon, double.MaxValue})
    Check(Run(Enumerable.Repeat(price, 5000).ToArray()).All(y => y == 50), "no artificial jump from zero");
var baseline = Run(real);
var snapshot = real.ToArray();
for (int length = 1; length <= real.Length; ++length)
    Compare(Run(real[..length]), baseline.Take(length).ToArray(), "closed bars", 0);
for (int n = 3; n <= 25; ++n)
    for (int m = 3; m <= 50; ++m)
        Compare(Run(real, n, m), Reference(real, n, m), $"grid {n}/{m}");
Compare(Run(real, 1, -3), Run(real, 3, 3), "minimum", 0);
Compare(Run(real, 100, 10000), Run(real, 25, 50), "maximum", 0);
Compare(real, snapshot, "never write into the input", 0);
foreach (double gap in new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity})
{
    double[] parts = [..real, gap, gap, ..real];
    Compare(Run(parts), [..baseline, double.NaN, double.NaN, ..baseline], "restart", 0);
}
Compare(Run(real.Select(x => -x).ToArray()), baseline.Select(y => 100 - y).ToArray(), "symmetry");
foreach (int power in new[] {-1020, -580, 510, 1000})
    Compare(Run(real.Select(x => Math.ScaleB(x, power)).ToArray()), baseline, "binary scale");
double[] alternating = Enumerable.Range(0, 200).Select(k => k % 2 == 0 ? 1d : -1d).ToArray();
Compare(Run(alternating.Select(x => x * double.MaxValue).ToArray()), Run(alternating), "overflow");
Compare(Run(alternating.Select(x => x * double.Epsilon).ToArray()), Run(alternating), "subnormals");
double[] flat = [..real, ..Enumerable.Repeat(real[^1], 5000)];
var held = Run(flat);
Check(Math.Abs(held[^1] - held[^2800]) < 1e-12, "unchanged ratio after decay");
Check(Run([1, Math.BitIncrement(1)])[1] > 50 && Run([1, Math.BitDecrement(1)])[1] < 50, "single ulp");
var restored = Run(real);
Compare(restored, baseline, "same instance", 0);
Check(!ReferenceEquals(baseline, restored), "independent arrays");
Check(baseline.All(y => y is >= 0 and <= 100), "bounds");
Console.WriteLine($"SVEIFT: {checks} checks passed");
