using System.Numerics;
using TSLabIndicators;

var block = new EhlersAdaptiveCyberCycle();
int cases = 0, bars = 0;
double error = 0;
try
{
    block.Execute(null!);
    throw new Exception("null source accepted");
}
catch (ArgumentNullException) { }

IList<double> Check(double[] data, string label)
{
    var copy = data.ToArray();
    var actual = block.Execute(data);
    var expected = Reference(data);
    if (!data.SequenceEqual(copy) || actual.Count != expected.Length)
        throw new Exception($"input or length: {label}");
    for (int i = 0; i < actual.Count; i++)
    {
        double delta = Math.Abs(actual[i] - expected[i]);
        if (!double.IsFinite(actual[i]) || delta > 1e-10 * Math.Max(1, Math.Abs(expected[i])))
            throw new Exception($"{label} at {i}: {actual[i]:R} vs {expected[i]:R}");
        error = Math.Max(error, delta);
    }
    bars += data.Length;
    cases++;
    return actual;
}

var sample = new double[] { 10, 12, 14, 14, 13, 11, 12, 18, 19, 20 };
if (!Check(sample, "seed").Take(7).SequenceEqual(new double[] { 0, .5, 0, -.5, -.25, -.25, .75 }))
    throw new Exception("first seven bars");
double[] gap = { double.NaN, 1, 2, 4, double.NaN, 5, 7, 10, double.NaN, 22 };
if (!Check(gap, "gaps").SequenceEqual(block.Execute(gap.Select(x => double.IsNaN(x) ? 0 : x).ToArray())))
    throw new Exception("NaN substitution");
foreach (double price in new[] { -30d, 0, 0.1, 100, 1e8 })
    if (Check(Enumerable.Repeat(price, 512).ToArray(), "constant").Any(y => y != 0))
        throw new Exception("flat input");
var ramp = Enumerable.Range(0, 512).Select(i => 100000000d + 0.125 * i).ToArray();
if (Check(ramp, "linear").Skip(2).Any(x => x != 0))
    throw new Exception("linear input");
// A one-ULP ramp must not acquire artificial curvature during smoothing.
var fineRamp = Enumerable.Range(0, 256).Select(i => 1e12 + i / 8192d).ToArray();
if (Check(fineRamp, "one-ULP linear steps").Skip(2).Any(x => x != 0))
    throw new Exception("rounding created a cycle");
var realProof = Check(new double[] { 46936.1, 46849.2, 46807.3, 47037.6, 47288.4, 47524.6, 47579, 47585.1, 47782.1, 47511.2, 47546.5, 47849.3, 47608.1, 47613.2, 46664.7, 46351.4 }, "Proof first two phases");
if (Math.Abs(realProof[15] - (-1152.3916845436113)) > 1e-9)
    throw new Exception("phase changed on second bar");
var realFinalRU = Check(new double[] { 81910, 81900, 81940, 81920, 81960, 81930, 81930, 81930, 81780, 81850, 81900, 81890, 81850, 81890, 81940, 81940 }, "FinalRU first two phases");
if (Math.Abs(realFinalRU[15] - (93.12883171981278)) > 1e-9)
    throw new Exception("phase changed on second bar");
var realRTS5 = Check(new double[] { 81900, 81880, 81890, 81890, 81870, 81870, 81910, 81930, 81910, 81910, 81870, 81890, 81860, 81880, 81900, 81890 }, "RTS5 first two phases");
if (Math.Abs(realRTS5[15] - (10.458761514026643)) > 1e-9)
    throw new Exception("phase changed on second bar");
var wave = Enumerable.Range(0, 240).Select(i => 31 + Math.Sin(i * i / 263d) + 2 * Math.Cos(i / 4d)).ToArray();
var full = Check(wave, "changing frequency");
for (int length = 0; length <= wave.Length; length++)
    if (!Check(wave[..length], "prefix").SequenceEqual(full.Take(length)))
        throw new Exception("history revised");
if (Check(wave[31..], "later start").SequenceEqual(full.Skip(31)))
    throw new Exception("missing initialization");
foreach (int length in new[] { 4, 6, 12, 39, 50, 120 })
    foreach (double scale in new[] { 1e-9, 1e-5, 1.0, 500.0 })
        Check(Enumerable.Range(0, 500).Select(i => scale * Math.Sin(2 * Math.PI * i / length)).ToArray(), "sine");
Check(Enumerable.Range(0, 10000).Select(i => i == 134 ? 100.0 : 0).ToArray(), "impulse");
Check(Enumerable.Range(0, 300).Select(i => i > 140 ? 1.25 : -1.25).ToArray(), "step");
Check(Enumerable.Range(0, 220).Select(i => i % 2 == 0 ? 1.0 : -1.0).ToArray(), "alternating");
if (!block.Execute(wave).SequenceEqual(full))
    throw new Exception("state crossed calls");
Console.WriteLine($"EhlersAdaptiveCyberCycle: {cases} cases, {bars} bars, maximum absolute difference {error:R}");

// Full arrays, complex phasors and direct convolution provide a separate reference.
static double[] Reference(double[] source)
{
    int n = source.Length;
    double Get(int i) => double.IsNaN(source[Math.Max(i, 0)]) ? 0 : source[Math.Max(i, 0)];
    var smooth = new double[n];
    var detrended = new double[n];
    var x = new double[n];
    var y = new double[n];
    var output = new double[n];
    var signal = Complex.Zero;
    var correlation = Complex.Zero;
    double period = 10;
    for (int i = 0; i < n; i++)
    {
        double Hilbert(double[] data)
        {
            double Lag(int k) => i >= k ? data[i - k] : 0;
            return (0.0962 * Lag(0) + 0.5769 * Lag(2) - 0.5769 * Lag(4) - 0.0962 * Lag(6)) * (0.075 * period + 0.54);
        }

        smooth[i] = (4 * Get(i) + 3 * Get(i - 1) + 2 * Get(i - 2) + Get(i - 3)) / 10;
        detrended[i] = Hilbert(smooth);
        x[i] = i >= 3 ? detrended[i - 3] : 0;
        y[i] = Hilbert(detrended);
        var next = new Complex(x[i] - Hilbert(y), y[i] + Hilbert(x));
        if (i != 0) next = 0.2 * next + 0.8 * signal;
        correlation = 0.8 * correlation + 0.2 * (signal * Complex.Conjugate(next));
        if (i == 1) correlation = new Complex(correlation.Real, 0);
        signal = next;
        double candidate = Math.Min(Math.Abs(correlation.Imaginary), Math.Abs(correlation.Real)) <= 1e-12
            ? period : Math.Tau / correlation.Phase;
        candidate = Math.Min(1.5 * period, Math.Max(0.67 * period, candidate));
        period = 0.8 * period + 0.2 * Math.Min(50, Math.Max(6, candidate));
        if (i < 7)
        {
            output[i] = (Get(i) - 2 * Get(i - 1) + Get(i - 2)) / 4;
            continue;
        }

        double alpha = Math.Clamp(2 / (period + 1), 0.05, 0.5);
        // Sum the second differences of the four input prices using the smoothing weights.
        double Difference(int k) => Get(k) - 2 * Get(k - 1) + Get(k - 2);
        double acceleration = (Difference(i) + 2 * Difference(i - 1) + 2 * Difference(i - 2) + Difference(i - 3)) / 6;
        output[i] = Math.Pow(1 - alpha / 2, 2) * acceleration
                  + 2 * (1 - alpha) * output[i - 1] - Math.Pow(1 - alpha, 2) * output[i - 2];
    }
    return output;
}
