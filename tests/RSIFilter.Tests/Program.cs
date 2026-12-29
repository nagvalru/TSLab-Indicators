using TSLabIndicators;

var indicator = new RSIFilter();
int checks = 0;
void Require(bool test, string label)
{
    if (!test) throw new Exception(label);
    checks++;
}
Require(indicator.RsiPeriod == 9 && indicator.Smooth == 3 &&
        indicator.UpTrendLevel == 40 && indicator.DnTrendLevel == 60, "defaults");

IList<double> Run(double[] x, int n = 9, int m = 3, int u = 40, int d = 60)
{
    indicator.RsiPeriod = n;
    indicator.Smooth = m;
    indicator.UpTrendLevel = u;
    indicator.DnTrendLevel = d;
    var result = indicator.Execute(x);
    Require(result.Count == x.Length, "length");
    return result;
}
void Same(IList<double> actual, IList<double> expected, string context)
{
    Require(actual.Count == expected.Count, "size");
    for (int i = 0; i < actual.Count; i++)
        Require(actual[i].Equals(expected[i]), $"{context} at {i}: {actual[i]} vs {expected[i]}");
}

// Decimal averages, direct RSI, and last activation / cancellation indices.
// JMA is separately covered by its own tests.
double[] Reference(double[] x, int n, int smoothing, int u, int d)
{
    var a = new double[x.Length];
    decimal gain = 0, loss = 0;
    for (int i = 0; i < x.Length; ++i)
    {
        decimal delta = i == 0 ? 0 : (decimal)x[i] - (decimal)x[i - 1];
        decimal w = i < n ? 1m / (i + 1) : 2m / (n + 1);
        gain = gain * (1 - w) + Math.Max(delta, 0) * w;
        loss = loss * (1 - w) + Math.Max(-delta, 0) * w;
        a[i] = gain + loss == 0 ? 50 : (double)(100 * gain / (gain + loss));
    }
    IList<double> r = smoothing == 0 ? a : new JMA {Length = smoothing, Phase = 100}.Execute(a);
    int lastUp = -1, lastDown = -1, endUp = -1, endDown = -1;
    var expected = new double[x.Length];
    for (int i = 0; i < x.Length; i++)
    {
        if (r[i] > 70) lastUp = i;
        if (r[i] < 30) lastDown = i;
        if (r[i] <= u) endUp = i;
        if (r[i] >= d) endDown = i;
        expected[i] = lastUp > endUp ? 1 : lastDown > endDown ? -1 : 0;
    }
    return expected;
}

for (int len = 0; len < 96; len++)
{
    double[] flat = Enumerable.Repeat(50d, len).ToArray();
    foreach (int m in new[] {0, 1, 3, 30})
        Same(Run(flat, 9, m), new double[len], "flat and short");
}
Same(Run([10, 11, 12, 12], 0, 0), [0, 1, 1, 1], "clamp zero period");
Same(Run([1, 2, 1, 2, 1, 1, 2], 1, 0), [0, 1, -1, 1, -1, -1, 1], "direct reversal");
Same(Run([2, 3, 3, 2, 2], 1, 0, 50, 50), [0, 1, 0, -1, 0], "one-bar neutral");
Same(Run([0, 4, -2, 2, 9], 9, 0), [0, 1, 0, 0, 1], "touch 40");
Same(Run([0, -4, 2, -2, -9], 9, 0), [0, -1, 0, 0, -1], "touch 60");
Same(Run([0, -3, 4], 9, 0), [0, -1, 0], "70 is not above 70");
Same(Run([0, 3, -4], 9, 0), [0, 1, 0], "30 is not below 30");
Require(Run([0, -3, 4.000000001], 9, 0)[2] == 1, "just above 70");
Require(Run([0, 3, -4.000000001], 9, 0)[2] == -1, "just below 30");
Same(Run([100, 101, 100, 101, 100, 100, 100], 9, 0), [0, 1, 1, 1, 1, 1, 1], "equal averages");
for (int n = 3; n <= 9; n++)
{
    for (int u = 30; u <= 50; u++)
        Same(Run([0, u, 2 * u - 100], n, 0, u, 60), [0, 1, 0], "exact up exit");
    for (int d = 50; d <= 70; d++)
        Same(Run([0, d - 100, 2 * d - 100], n, 0, 40, d), [0, -1, 0], "exact down exit");
}
var tie = Enumerable.Repeat(50d, 200).Concat(new[] {55d, 51}).Concat(Enumerable.Repeat(51d, 5000)).ToArray();
Require(Run(tie, 9, 0).Skip(200).All(y => y == 1), "balance after a long pause");
Require(Run(tie, 9, 0, 50, 60).Skip(201).All(y => y == 0), "50 cancels uptrend");
Same(Run([double.MaxValue, -double.MaxValue, double.MaxValue], 9, 0), [0, -1, -1], "extremes");

// BTCUSDT M1, Bybit, 2026-12-10, 09:01-12:32.
double[] real =
[
    47659.5, 47531.3, 47493.7, 47583.8, 47579.7, 47553.1, 47555.8, 47517.7,
    47504.2, 47554.1, 47596.1, 47623.4, 47608.7, 47609.8, 47625.4, 47605.2,
    47572.7, 47616, 47671.3, 47696.7, 47748.6, 47732, 47762.4, 47736.3,
    47686.1, 47679, 47683.7, 47627, 47673.5, 47599.6, 47650.4, 47657.2,
    47623.6, 47640.6, 47607.2, 47625, 47655.7, 47745, 47832, 47781,
    47865, 47873, 47931.1, 47925.8, 47868.1, 47875.7, 47871.5, 47882,
    47918.6, 47869, 47778.2, 47744, 47787, 47769.3, 47650.8, 47697.7,
    47748.9, 47742.5, 47751.6, 47784.9, 47803.8, 47802.6, 47824.9, 47850,
    47823, 47823, 47854.8, 47890.7, 47884.5, 47863.9, 47872.4, 47796.1,
    47773.3, 47766.1, 47752.2, 47766.2, 47746.9, 47785, 47776.6, 47821,
    47834.2, 47822.1, 47814.3, 47828.5, 47857.2, 47844, 47820, 47819.7,
    47859.1, 47853.1, 47849.1, 47858.9, 47842.3, 47856, 47850.4, 47810.3,
    47829.1, 47800, 47812.8, 47824.7, 47849.3, 47833.1, 47815.7, 47797.5,
    47805.7, 47794.3, 47808.3, 47815.7, 47771.1, 47800.1, 47813.4, 47814.8,
    47853.8, 47846.3, 47847.1, 47822.7, 47863.6, 47879.1, 47883.1, 47907.8,
    47868.9, 47871.2, 47841.7, 47857.5, 47888.4, 47909.2, 47875.3, 47901.3,
    48207.2, 48228.7, 48150.2, 48181.7, 48223.9, 48151.1, 48136.9, 48116.3,
    48065.6, 48090, 48200, 48261.8, 48252.3, 48259.1, 48236.3, 48247.6,
    48171.6, 48173.1, 48143.9, 48132, 48217.2, 48227.7, 48143.4, 48135.4,
    48170.5, 48164, 48120.2, 48193.8, 48186.4, 48145.4, 48144.3, 48169.2,
    48201.7, 48164.3, 48167.4, 48150.2, 48147, 48099.2, 48134.3, 48149.8,
    48150.2, 48169.2, 48150.1, 48143, 48145, 48175.8, 48183.3, 48221.8,
    48228.1, 48237.3, 48213.5, 48179.9, 48150.1, 48178.4, 48174.1, 48156.7,
    48128.4, 48169.9, 48224.3, 48195.1, 48193.2, 48219.6, 48181.6, 48188.9,
    48206.5, 48238.9, 48231.9, 48191.1, 48192.9, 48200, 48177.7, 48198.1,
    48209.1, 48207.3, 48270.8, 48286.2, 48216.2, 48202.5, 48182.8, 48179.4,
    48166.8, 48202.2, 48185.4, 48188.2,
];
var original = real.ToArray();
foreach (int n in new[] {1, 2, 9, 14, 30, 50, 60})
foreach (int m in new[] {0, 1, 3, 10, 30})
foreach (var (u, d) in new[] {(30, 50), (40, 60), (50, 70), (50, 50)})
    Same(Run(real, n, m, u, d), Reference(real, n, m, u, d), $"n={n} m={m} u={u} d={d}");
Same(Run(real, 99, 99, 90, 99), Run(real, 60, 30, 50, 70), "upper bounds");
Same(Run(real, -1, -1, -1, -1), Run(real, 1, 0, 30, 50), "lower bounds");
var full = Run(real).ToArray();
for (int i = 0; i <= real.Length; i++)
    Same(Run(real[..i]), full[..i], $"prefix {i}");
foreach (double gap in new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity})
{
    double[] split = [gap, .. real, gap, gap, .. real, gap];
    Same(Run(split), [double.NaN, .. full, double.NaN, double.NaN, .. full, double.NaN], "restart");
}
Require(original.SequenceEqual(real), "input preserved");
real[^1] += 500;
Same(Run(real), Reference(real, 9, 3, 40, 60), "last price revised");
Same(Run(original), full, "same instance reused");
Console.WriteLine($"RSIFilter: {checks} checks passed.");
