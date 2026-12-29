using TSLabIndicators;

var block = new Laguerre();
if (block.Gamma != 0.7 || block.Smooth != 1) throw new Exception("defaults");

long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent recurrence in price levels, evaluated in decimal arithmetic.
// The smoothing stage must agree with the standalone JMA at phase +100.
static double[] Raw(double[] source, decimal g)
{
    var output = new double[source.Length];
    decimal l0 = 0, l1 = 0, l2 = 0, l3 = 0, r = 50;
    bool seed = true;
    for (int i = 0; i < source.Length; i++)
    {
        if (!double.IsFinite(source[i]))
        {
            output[i] = double.NaN;
            seed = true;
            continue;
        }
        decimal x = (decimal)source[i];
        if (seed)
        {
            l0 = l1 = l2 = l3 = x;
            r = 50;
            seed = false;
        }
        decimal p = (1 - g) * x + g * l0;
        decimal q = l0 + g * (l1 - p);
        decimal s = l1 + g * (l2 - q);
        decimal t = l2 + g * (l3 - s);
        decimal gain = 0, loss = 0;
        foreach (var z in new[] { p - q, q - s, s - t })
            if (z >= 0) gain += z; else loss -= z;
        if (gain + loss > 0) r = 100 * gain / (gain + loss);
        output[i] = (double)r;
        (l0, l1, l2, l3) = (p, q, s, t);
    }
    return output;
}
void Series(IList<double> actual, IList<double> expected, double tolerance = 0)
{
    Check(actual.Count, expected.Count);
    for (int i = 0; i < actual.Count; i++) Check(actual[i], expected[i], tolerance);
}
void Verify(double[] input, double gamma)
{
    var raw = new Laguerre { Gamma = gamma, Smooth = 0 }.Execute(input);
    Series(raw, Raw(input, (decimal)gamma), 1e-8);
    for (int n = 1; n <= 25; n++)
    {
        var p = new Laguerre { Gamma = gamma, Smooth = n };
        var y = p.Execute(input);
        Series(y, new JMA { Length = n, Phase = 100 }.Execute(raw));
        foreach (int size in new[] { 0, 1, n - 1, n, n + 60, n + 61, 110 })
            if (size <= input.Length) Series(p.Execute(input[..size]), y.Take(size).ToArray());
    }
}

// BTCUSDT, 1 minute, 2026-12-10 13:00 to 15:10 UTC.
double[] real = [
    48255.2, 48237.1, 48275.3, 48350, 48497.6, 48416.1, 48309.1, 48364.1, 48346.4, 48355.3,
    48370.9, 48362.7, 48391.9, 48402.7, 48392, 48364.4, 48419, 48459.1, 48501.1, 48512.6,
    48493.7, 48459.1, 48435.8, 48415.2, 48460.9, 48431.1, 48448, 48345.4, 48421.8, 48479,
    48109.9, 48186.6, 48086.9, 48069.9, 48012.2, 48140.9, 48092.6, 48065.1, 48069.5, 48099,
    48037.1, 47930.2, 48008.8, 48069.8, 48045.5, 48118, 48136.9, 48064.7, 48101.6, 48000.2,
    47968.8, 47995.8, 48043.6, 48059.3, 48060.9, 48072.4, 48074.1, 48177, 48153.1, 48120.7,
    48151, 48169.3, 48154.6, 48290.4, 48327.1, 48221.8, 48144, 48264, 48299.4, 48211.8,
    48207.8, 48167.7, 48182.5, 48237, 48205, 48234.8, 48206.1, 48208.8, 48234.5, 48330.9,
    48386.8, 48338.5, 48326.6, 48395.7, 48344, 48360, 48278.7, 48317.6, 48314.1, 48338,
    48516.3, 48495.3, 48415.2, 48182.4, 48149.5, 48207.5, 48091.7, 48118.8, 48207.2, 48116.1,
    48196.2, 48184.5, 48258.3, 48205, 48128.6, 48219.9, 48141.8, 48075.7, 47985.5, 48123.9,
    48148.8, 48209.6, 48164.7, 48163.3, 48127.9, 48219.8, 48239.1, 48136.7, 47940.7, 47858.5,
    47912.2, 47629.1, 47541.8, 47501.5, 47611.4, 47576.4, 47461.5, 47436.3, 47455.9, 47630.5,
    47625.8
];
var random = new Random(224);
double[] noise = Enumerable.Range(0, 1300).Select(i => random.Next(-3000, 3000) / 8d).ToArray();
double[] gap = [double.NaN, .. real, double.PositiveInfinity, double.NaN, .. noise, double.NegativeInfinity, 8, 8, 6];
foreach (double g in Enumerable.Range(0, 11).Select(i => i / 10d).Append(.93))
{
    Verify(real, g);
    Verify(gap, g);
    foreach (var x in new[] { 0d, 100, -100, double.MaxValue })
        foreach (int n in new[] { 0, 1, 25 })
            Series(new Laguerre { Gamma = g, Smooth = n }.Execute(Enumerable.Repeat(x, 720).ToArray()),
                Enumerable.Repeat(50d, 720).ToArray(), 1e-12);
}
// The control panel can drift by a few last bits after repeated 0.1 steps.
foreach (var (value, intended) in new[] { (0.9999999999999999, 1d),
    (2.7755575615628914e-17, 0d), (.7999999999999999, .8) })
{
    var dial = new Laguerre { Gamma = value };
    var direct = new Laguerre { Gamma = intended };
    Series(dial.Execute(real), direct.Execute(real));
    Series(dial.Execute([1, 2, 1, 1, 1, 1, 1, 1]), direct.Execute([1, 2, 1, 1, 1, 1, 1, 1]));
}
var plain = new Laguerre { Gamma = 0, Smooth = 0 };
Series(plain.Execute(new double[] { 100, 102, 101, 104, 104, 104, 104, 103, 103, 103, 103 }),
    new double[] { 50, 100, 200d / 3, 500d / 6, 75, 100, 100, 0, 0, 0, 0 }, 1e-13);
var ramp = Enumerable.Range(0, 750).Select(i => (double)i).ToArray();
foreach (double g in new[] { 0, .1, .7, .99 })
{
    var p = new Laguerre { Gamma = g, Smooth = 0 };
    var y = p.Execute(noise);
    Series(p.Execute(noise.Select(x => 1e12 + x).ToArray()), y);
    Series(p.Execute(noise.Select(x => -x).ToArray()), y.Select(x => 100 - x).ToArray(), 1e-11);
    foreach (int k in new[] { -1074, -800, 990, 1023 })
        Series(p.Execute(new double[] { 0, 1, -1, 0, 1 }.Select(x => Math.ScaleB(x, k)).ToArray()),
            p.Execute(new double[] { 0, 1, -1, 0, 1 }), 1e-10);
    Check(p.Execute(ramp)[^1], 100);
    Check(p.Execute(ramp.Reverse().ToArray())[^1], 0);
    var tail = p.Execute([0, 1, .. Enumerable.Repeat(1d, 3500)]);
    Check(tail[^1], 100);
}
foreach (var p in new[] { new Laguerre { Gamma = -0.01 }, new Laguerre { Gamma = double.NaN },
    new Laguerre { Gamma = 1.01 }, new Laguerre { Smooth = -1 }, new Laguerre { Smooth = 26 } })
{
    try { p.Execute(real); throw new Exception("missing validation"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { checks++; }
Console.WriteLine($"Laguerre OK: {checks} checks, {real.Length} BTCUSDT closes");
