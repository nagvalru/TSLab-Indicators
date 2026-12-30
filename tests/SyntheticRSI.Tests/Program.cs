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

// Independent reference: build price levels, fit the regression by least
// squares and only then subtract adjacent moving-average values.
static double[] Mean(double[] x, int length, int method)
{
    var y = new double[x.Length];
    for (int i = 0; i < x.Length; i++)
    {
        int n = Math.Min(i + 1, length);
        if (n == 1) y[i] = x[i];
        else if (method == 1) y[i] = ((length - 1) * y[i - 1] + 2 * x[i]) / (length + 1);
        else if (method == 2 && i >= n) y[i] = (y[i - 1] * (n - 1) + x[i]) / n;
        else if (method == 5)
            y[i] = (3 * y[i - 1] + 2 * (x[i] - y[i - 1]) / (length + 1) - y[Math.Max(0, i - 2)]) / 2;
        else
        {
            double mean = 0, weighted = 0, xy = 0, xx = 0;
            for (int j = 0; j < n; j++)
            {
                double offset = j - (n - 1) * .5, v = x[i - n + 1 + j];
                mean += v;
                weighted += v * (j + 1);
                xy += offset * v;
                xx += offset * offset;
            }
            y[i] = method switch
            {
                3 => weighted / (n * (n + 1) / 2),
                4 => mean / n + xy / xx * ((n - 1) * .5),
                _ => mean / n
            };
        }
    }
    return y;
}

static double[] Index(double[] x, int period)
{
    var value = new double[x.Length];
    double up = 0, total = 0;
    for (int i = 0; i < x.Length; i++)
    {
        double delta = i == 0 ? 0 : x[i] - x[i - 1];
        double k = i < period ? 1.0 / (i + 1) : 2.0 / (period + 1);
        up = up * (1 - k) + k * Math.Max(0, delta);
        total = total * (1 - k) + k * Math.Abs(delta);
        value[i] = total == 0 ? 50 : 100 * up / total;
    }
    return value;
}

static double[] Raw(double[] x, SyntheticRSI s)
{
    var a = Index(Mean(x, s.emaLength1, s.maMethod), s.rsiLength1);
    var b = Index(Mean(x, s.emaLength2, s.maMethod), s.rsiLength2);
    var c = Index(Mean(x, s.emaLength3, s.maMethod), s.rsiLength3);
    return a.Select((v, i) => (v * 3 + b[i] * 2 + c[i]) / 6).ToArray();
}

var block = new SyntheticRSI();
Check((block.emaLength1, block.emaLength2, block.emaLength3) == (48, 24, 12), "price defaults");
Check((block.rsiLength1, block.rsiLength2, block.rsiLength3) == (32, 16, 8), "RSI defaults");
Check((block.maMethod, block.Output, block.postSmooth, block.rsiSignalLength) == (1, 0, 5, 8), "defaults");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");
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
var rising = Enumerable.Range(0, 470).Select(i => (double)i).ToArray();
foreach (int method in Enumerable.Range(0, 6))
{
    var s = new SyntheticRSI { maMethod = method, postSmooth = 0 };
    foreach (var x in new[] { sample, data })
    {
        var raw = Raw(x, s);
        Compare(s.Execute(x), raw, $"raw {method}");
        for (int n = 3; n <= 50; n++)
        {
            var z = new SyntheticRSI { maMethod = method, postSmooth = 0, emaLength1 = n,
                emaLength2 = 53 - n, emaLength3 = n, rsiLength1 = 53 - n, rsiLength2 = n,
                rsiLength3 = n, rsiSignalLength = n };
            var reference = Raw(x, z);
            Compare(z.Execute(x), reference, $"price {method} {n}");
            z.Output = 1;
            z.postSmooth = n % 21;
            Compare(z.Execute(x), Mean(reference, n, method), $"signal {method} {n}");
        }
    }
    Check(s.Execute(rising).Skip(1).All(v => v == 100), "rise");
    Check(s.Execute(rising.Reverse().ToArray()).Skip(1).All(v => v == 0), "fall");
    var normal = s.Execute(data);
    foreach (int power in new[] { -950, 1000 })
        Compare(s.Execute(data.Select(z => Math.ScaleB(z, power)).ToArray()), normal, "scaled");
    foreach (int output in new[] { 0, 1 })
    {
        s.Output = output;
        s.postSmooth = 5;
        Check(s.Execute(Enumerable.Repeat(.1, 360).ToArray()).All(y => y == 50), "no artificial move");
        var whole = s.Execute(data);
        foreach (int n in new[] { 1, 2, 3, 32, 48, 65, 66, 75, 156, 393, 606 })
            Compare(s.Execute(data[..n]), whole.Take(n).ToArray(), "closed bars", 0);
        foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            var joined = data.Append(gap).Concat(data).ToArray();
            Compare(s.Execute(joined), whole.Append(double.NaN).Concat(whole).ToArray(), "restart", 0);
        }
    }
}
foreach (int n in Enumerable.Range(1, 20))
{
    var raw = new SyntheticRSI { postSmooth = 0 }.Execute(data);
    var main = new SyntheticRSI { postSmooth = n, rsiSignalLength = 50 }.Execute(data);
    Compare(main, new JMA { Length = n, Phase = 100 }.Execute(raw), $"JMA {n}", 0);
}
var equal = new SyntheticRSI { maMethod = 0, postSmooth = 0 };
Compare(equal.Execute(new[] { 100d, 102, 98 }), new[] { 50d, 100, 50 }, "balanced");
Compare(equal.Execute(new[] { 1e308, -1e308, 1e308 }), new[] { 50d, 0, 25 }, "overflow");
Console.WriteLine($"Synthetic RSI: {checks} checks passed");
