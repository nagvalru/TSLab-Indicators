using TSLabIndicators;

int checks = 0;
var block = new InverseFisherRSI();
void Check(bool valid, string reason)
{
    if (!valid) throw new Exception(reason);
    checks++;
}
Check(block.RSI_Period == 5 && block.MA_Period == 9, "default periods");
IList<double> Run(double[] prices, int n = 5, int m = 9)
{
    block.RSI_Period = n;
    block.MA_Period = m;
    var output = block.Execute(prices);
    Check(output.Count == prices.Length, "length");
    return output;
}
void Compare(IList<double> output, IList<double> reference, string reason, double tol = 2e-13)
{
    Check(output.Count == reference.Count, reason);
    for (int i = 0; i < output.Count; ++i)
    {
        if (!(output[i].Equals(reference[i]) || Math.Abs(output[i] - reference[i]) <= tol))
            throw new Exception($"{reason} [{i}] {output[i]:R} vs {reference[i]:R}");
        checks++;
    }
}

// Independent direct sums over past changes, then a direct weighted average
// and the exponential form of the inverse Fisher transform.
double[] Reference(double[] prices, int n, int m)
{
    var rsi = new double[prices.Length];
    var result = new double[prices.Length];
    double decay = (n - 1.0) / (n + 1);
    int start = 0;
    for (int i = 0; i < prices.Length; i++)
    {
        if (!double.IsFinite(prices[i]))
        {
            result[i] = double.NaN;
            start = i + 1;
            continue;
        }
        double gain = 0, loss = 0, w = 1;
        for (int j = i; j > start; j--, w *= decay)
        {
            double change = prices[j] - prices[j - 1];
            if (change > 0) gain += w * change;
            else loss -= w * change;
        }
        rsi[i] = gain + loss == 0 ? 50 : 100 * gain / (gain + loss);
        if (i - start + 1 < m) continue;
        double sum = 0;
        for (int j = 0; j < m; ++j) sum += (m - j) * rsi[i - j];
        double mean = sum / (m * (m + 1) / 2);
        double exp = Math.Exp(0.2 * (mean - 50));
        result[i] = (exp - 1) / (exp + 1);
    }
    return result;
}

// BTCUSDT M1, Bybit, 2026-12-10, 13:22-16:53.
double[] real =
[
    48435.8, 48415.2, 48460.9, 48431.1, 48448, 48345.4, 48421.8, 48479,
    48109.9, 48186.6, 48086.9, 48069.9, 48012.2, 48140.9, 48092.6, 48065.1,
    48069.5, 48099, 48037.1, 47930.2, 48008.8, 48069.8, 48045.5, 48118,
    48136.9, 48064.7, 48101.6, 48000.2, 47968.8, 47995.8, 48043.6, 48059.3,
    48060.9, 48072.4, 48074.1, 48177, 48153.1, 48120.7, 48151, 48169.3,
    48154.6, 48290.4, 48327.1, 48221.8, 48144, 48264, 48299.4, 48211.8,
    48207.8, 48167.7, 48182.5, 48237, 48205, 48234.8, 48206.1, 48208.8,
    48234.5, 48330.9, 48386.8, 48338.5, 48326.6, 48395.7, 48344, 48360,
    48278.7, 48317.6, 48314.1, 48338, 48516.3, 48495.3, 48415.2, 48182.4,
    48149.5, 48207.5, 48091.7, 48118.8, 48207.2, 48116.1, 48196.2, 48184.5,
    48258.3, 48205, 48128.6, 48219.9, 48141.8, 48075.7, 47985.5, 48123.9,
    48148.8, 48209.6, 48164.7, 48163.3, 48127.9, 48219.8, 48239.1, 48136.7,
    47940.7, 47858.5, 47912.2, 47629.1, 47541.8, 47501.5, 47611.4, 47576.4,
    47461.5, 47436.3, 47455.9, 47630.5, 47625.8, 47761.5, 47856.2, 47973.7,
    47872.3, 47782.6, 47973.9, 47846.5, 47739.1, 47733.7, 47762.5, 47724.3,
    47736.5, 47564.7, 47529.1, 47537.8, 47516.7, 47461.9, 47535.2, 47575,
    47543.1, 47396, 47291.9, 47346.5, 47358.8, 47421.4, 47578.7, 47606.4,
    47561.2, 47606.9, 47635.5, 47632, 47617.9, 47623.1, 47692.7, 47739.4,
    47565.3, 47465.4, 47495.7, 47509.6, 47467.9, 47441.3, 47534.5, 47501.2,
    47437.3, 47460, 47399.9, 47372.9, 47200, 47221.2, 47263.7, 47245,
    47285.4, 47350, 47274.3, 47312.7, 47389.6, 47394.1, 47357.2, 47306.3,
    47369.4, 47418.4, 47410.2, 47449, 47455.2, 47447, 47526, 47495.8,
    47521.8, 47574.6, 47556.7, 47557.6, 47520.4, 47489.3, 47491.8, 47594.8,
    47553.5, 47545.3, 47563.5, 47583.3, 47565, 47585.1, 47583.1, 47627.9,
    47588.3, 47521.9, 47474.3, 47508.9, 47488, 47563.3, 47584.1, 47447.3,
    47433, 47523, 47544.8, 47606, 47627.8, 47639.9, 47628, 47620.7,
    47574, 47599.7, 47604.2, 47668.1,
];
var original = real.ToArray();
for (int n = 3; n <= 25; ++n)
    for (int m = 3; m <= 50; ++m)
        Compare(Run(real, n, m), Reference(real, n, m), $"n={n} m={m}");
Check(real.SequenceEqual(original), "source changed");

for (int size = 0; size <= 52; ++size)
{
    var sample = real[..size];
    Compare(Run(sample), Reference(sample, 5, 9), $"short {size}");
    Compare(Run(Enumerable.Repeat(42.0, size).ToArray()), new double[size], "flat");
}
Check(Run(real)[8] != 0, "missing first full window");
Compare(Run([10, 10, 11], 5, 3), [0, 0, Math.Tanh(2.5)], "initial neutral values");
Compare(Run([10, 10, 9], 5, 3), [0, 0, Math.Tanh(-2.5)], "initial decline");
Compare(Run(real, -10, -5), Run(real, 3, 3), "minimum periods");
Compare(Run(real, 100, 100), Run(real, 25, 50), "maximum periods");
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] broken = [gap, .. real[..12], gap, gap, .. real, gap];
    Compare(Run(broken), Reference(broken, 5, 9), "restart after a gap");
}
double[] pause = [.. real[..100], .. Enumerable.Repeat(real[99], 5000), real[99] + 1];
var paused = Run(pause);
Check(paused[110] == paused[^2] && paused[^1] > paused[^2], "long flat interval");
double[] signs = Enumerable.Range(0, 70).Select(i => (double)(i % 3 - 1)).ToArray();
signs[0] = 1;
signs[1] = -1;
foreach (double scale in new[] { double.Epsilon, 1e-290, 1e290, double.MaxValue })
    Compare(Run(signs.Select(x => x * scale).ToArray()), Reference(signs, 5, 9), "price scale");
double[] wide = [double.MaxValue, 0, .. new double[2097], double.Epsilon];
Check(Math.Abs(Run(wide, 3, 3)[^1] - Math.Tanh(-2.5)) < 1e-13, "extreme decay");
foreach (var end in new[] { 1, 3, 8, 9, 10, 20, 50, real.Length - 1 })
    Compare(Run(real[..end]), Run(real).Take(end).ToArray(), "prefix", 0);
Console.WriteLine($"Inverse Fisher RSI: {checks} checks passed, 1104 period pairs.");
