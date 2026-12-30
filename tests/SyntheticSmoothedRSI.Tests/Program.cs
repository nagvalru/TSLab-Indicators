using TSLabIndicators;

int checks = 0;
void Check(bool ok, string issue)
{
    if (!ok) throw new Exception(issue);
    checks++;
}

void Compare(IList<double> got, IList<double> expected, string message, double epsilon = 1e-8)
{
    Check(got.Count == expected.Count, message);
    for (int i = 0; i < got.Count; ++i)
        Check(got[i].Equals(expected[i]) || Math.Abs(got[i] - expected[i]) <= epsilon,
            $"{message} at {i}: {got[i]:R} vs {expected[i]:R}");
}

// The reference constructs each price average explicitly. It sums positive
// and negative changes over a slice, then filters each RSI separately.
static double[] Mean(double[] x, int length)
{
    var y = new double[x.Length];
    for (int i = 0; i < x.Length; ++i)
        y[i] = i == 0 ? x[i] : y[i - 1] + (x[i] - y[i - 1]) * 2 / (length + 1);
    return y;
}

static double[] Index(double[] price, int average, int length, bool smooth)
{
    double[] y = Mean(price, average), result = new double[y.Length];
    double last = 50, older = 50;
    for (int i = 0; i < y.Length; i++)
    {
        double net = 0, total = 0;
        for (int j = Math.Max(1, i - length + 1); j <= i; ++j)
        {
            net += y[j] - y[j - 1];
            total += Math.Abs(y[j] - y[j - 1]);
        }
        double raw = total == 0 ? 50 : 50 + 50 * net / total;
        result[i] = smooth ? (raw + last * 2 + older) / 4 : raw;
        older = last;
        last = raw;
    }
    return result;
}

static double[][] Reference(double[] x, SyntheticSmoothedRSI s)
{
    var a = Index(x, s.emaLength1, s.rsiLength1, s.postSmooth > 0);
    var b = Index(x, s.emaLength2, s.rsiLength2, s.postSmooth > 0);
    var c = Index(x, s.emaLength3, s.rsiLength3, s.postSmooth > 0);
    var main = a.Select((v, i) => (v * 3 + b[i] * 2 + c[i]) / 6).ToArray();
    var signal = Mean(main, s.rsiSignalLength);
    var pulse = new double[x.Length];
    for (int i = 1; i < x.Length; ++i)
    {
        int now = main[i].CompareTo(signal[i]);
        int previous = main[i - 1].CompareTo(signal[i - 1]);
        if (previous == -now) pulse[i] = now;
    }
    return [main, signal, pulse];
}

var s = new SyntheticSmoothedRSI();
Check((s.emaLength1, s.emaLength2, s.emaLength3) == (48, 24, 12), "EMA defaults");
Check((s.rsiLength1, s.rsiLength2, s.rsiLength3) == (32, 16, 8), "RSI defaults");
Check((s.Output, s.postSmooth, s.rsiSignalLength) == (0, 1, 8), "defaults");
Check(s.Execute(Array.Empty<double>()).Count == 0, "empty");
Compare(s.Execute(new[] { 4d, 6, 8, 10 }), new[] { 50d, 62.5, 87.5, 100 }, "start", 0);
Compare(s.Execute(new[] { 4d, 3, 2, 1 }), new[] { 50d, 37.5, 12.5, 0 }, "decline", 0);
var sample = new double[] {
    50205.7, 50144.2, 50108.2, 50105.8, 50116.4, 50160.1, 50182.1, 50149.1, 50070, 50167,
    50261.9, 50189.9, 50223.6, 50122, 50134.9, 50240, 50235.9, 50327.8, 50283.2, 50201,
    50203.5, 50203.3, 50200.6, 50171.6, 50153, 50159.9, 50147, 50136.8, 50090, 50107.3,
    50116.5, 50005.9, 50160, 50115.5, 50069.3, 50166.6, 50242.5, 50172.6, 50166.1, 50181.2,
    49834.8, 49987.6, 49924.3, 50061.1, 50057, 49953, 49981.1, 50007.8, 49992.9, 49896.5,
    49939.3, 49964.3, 49949.6, 49932.7, 49918.7, 49926.2, 49899.9, 49962.1, 49966, 49992.2,
    49997.5, 49981.3, 49994.9, 49992.7, 50017.4, 50033.2, 50092.5, 50115, 50128.9, 50103.1,
    50139.1, 50202.2, 50158.8, 50115.6, 50110, 50057.6, 50100, 50145.1, 50121.4, 50195.1,
    50144.3, 50150.3, 50191.1, 50208.6, 50270, 50250, 50193, 50130.8, 50094.4, 50096.6,
    50141, 50174.8, 50197.2, 50187.6, 50248.5, 50263.3, 50207.3, 50246.1, 50236.7, 50247.5,
    50281.2, 50246.6, 50206.6, 50219.2, 50248.2, 50238.1, 50283.8, 50365.7, 50366.5, 50318.7,
    50297.5, 50281.7, 50401.2, 50403.6, 50396.2, 50374.1, 50334.8, 50378.3, 50339.6, 50340,
    50301.2, 50279.4, 50323.9, 50282.9, 50268.4, 50217.9, 50249.5, 50257.6, 50266.6, 50271.1,
    50252.8, 50183.4, 50186.9, 50181.9, 50210.6, 50212.6, 50313.7, 50250.7, 50241.3, 50228.9,
    50280.5, 50288, 50345.4, 50327.6, 50319.9, 50317.8, 50370.6, 50337.5, 50281.7, 50272.2,
    50288.6, 50298.4, 50372.6, 50334.1, 50380.6, 50391.9, 50396.8, 50400, 50463.2, 50567,
    50587.9, 50540.4, 50576.4, 50540.1, 50541.9, 50532.6, 50560, 50566.7, 50506.4, 50520.4,
    50503.4, 50500.9, 50489.4, 50413.9, 50431, 50408.8, 50358, 50395.9, 50437.8, 50402.8,
    50365, 50275.6, 50240, 50202, 50187.7, 50213.3, 50203.9, 50172.6, 50123.9, 50174.7,
    50224.3, 50240, 50202.9, 50166.6, 50157.6, 50132.9, 50160.1, 50175.4, 50177.1, 50134,
    50095.9, 50073.8, 50054.4, 50062.4, 50051.2, 50070, 50047.3, 50068.5, 50146.9, 50100.8,
    50105.8, 50064.3, 49991, 49994.9, 49969.3, 49999.6, 50072.5, 50095.6, 50062.9, 50004.7,
    50004.8, 49998.8, 49964.7, 49945.6, 49921.5, 49924.8, 49918.4, 49928, 49890.4, 49904.9,
    49836.2, 49825, 49777.8, 49770, 49782.2, 49806.1, 49790, 49734.1, 49699.5, 49709.2,
};
var data = Enumerable.Range(0, 607).Select(i => 32 + 3 * Math.Sin(i * .05) + Math.Cos(i * .72)).ToArray();
foreach (var x in new[] { sample, data })
foreach (int smooth in new[] { 0, 1 })
{
    for (int n = 3; n <= 50; ++n)
    {
        var block = new SyntheticSmoothedRSI { postSmooth = smooth, emaLength1 = n,
            emaLength2 = 53 - n, emaLength3 = n, rsiLength1 = 53 - n,
            rsiLength2 = n, rsiLength3 = n, rsiSignalLength = n };
        var expected = Reference(x, block);
        for (int output = 0; output < 3; ++output)
        {
            block.Output = output;
            Compare(block.Execute(x), expected[output], $"mode {output}, n={n}, smooth={smooth}");
        }
    }

    for (int output = 0; output < 3; ++output)
    {
        s = new SyntheticSmoothedRSI { postSmooth = smooth, Output = output };
        var whole = s.Execute(x);
        Compare(whole, Reference(x, s)[output], "default");
        Check(s.Execute(Enumerable.Repeat(.1, 900).ToArray()).All(y => y == (output == 2 ? 0 : 50)), "flat");
        foreach (int power in new[] { -950, 1000 })
            Compare(s.Execute(data.Select(z => Math.ScaleB(z, power)).ToArray()), s.Execute(data), "scale", 0);
        foreach (int n in new[] { 1, 2, 3, 8, 16, 32, 48, 49, 50, 51, 160, x.Length - 1 })
            Compare(s.Execute(x[..n]), whole.Take(n).ToArray(), "prefix", 0);
        foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            Compare(s.Execute(x.Append(gap).Concat(x).ToArray()), whole.Append(double.NaN).Concat(whole).ToArray(), "restart", 0);
        if (smooth == 1)
        {
            s.postSmooth = 20;
            Compare(s.Execute(x), whole, "positive smoothing flag", 0);
        }
    }
}

// EMA(3) changes by +3, then -1. The main and signal values meet at
// exactly 75. A touch on either bar must not produce a crossover.
var edge = new SyntheticSmoothedRSI { emaLength1 = 3, emaLength2 = 3, emaLength3 = 3,
    rsiLength1 = 3, rsiLength2 = 3, rsiLength3 = 3, rsiSignalLength = 3, postSmooth = 0 };
foreach (int direction in new[] { -1, 1 })
{
    double a = 1024 + 6 * direction, b = 1024 + direction;
    var touch = new[] { 1024d, a, b, 1024 - direction * 12 };
    edge.Output = 0;
    Check(edge.Execute(touch)[2] == 50 + 25 * direction, "main at touch");
    edge.Output = 1;
    Check(edge.Execute(touch)[2] == 50 + 25 * direction, "signal at touch");
    edge.Output = 2;
    Compare(edge.Execute(touch), new double[4], "touch and separation", 0);
    foreach (var next in new[] { Math.BitDecrement(b), Math.BitIncrement(b) })
    {
        var price = new[] { 1024d, a, next };
        Check(edge.Execute(price)[2] == (Math.Sign(next - b) == direction ? 0 : -direction), "one ULP");
    }
}
foreach (int mode in new[] { 0, 1, 2 })
{
    edge.Output = mode;
    var x = new[] { 1e308, -1e308, 1e308, 0d, 1e308, 0d };
    Compare(edge.Execute(x), edge.Execute(new[] { 1d, -1, 1, 0, 1, 0 }), "large");
}
Console.WriteLine($"Synthetic Smoothed RSI: {checks} checks passed");
