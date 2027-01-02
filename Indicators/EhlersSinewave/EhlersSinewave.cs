using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Sinewave", "Синусоида Элерса")]
[HelperName("Ehlers Sinewave", Language = Constants.En)]
[HelperName("Синусоида Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersSinewave))]
[BlockHelperDescription(nameof(EhlersSinewave), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersSinewave), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersSinewave : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersSinewave) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersSinewave) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersSinewave) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int Period { get; set; } = 10;

    public IList<double> Execute(IList<double> source) =>
        SinewavePhase.Calculate(source, Period, false);
}

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers LeadSine", "Линия LeadSine Элерса")]
[HelperName("Ehlers LeadSine", Language = Constants.En)]
[HelperName("Линия LeadSine Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersLeadSine))]
[BlockHelperDescription(nameof(EhlersLeadSine), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersLeadSine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersLeadSine : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersLeadSine) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersLeadSine) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLeadSine) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int Period { get; set; } = 10;

    public IList<double> Execute(IList<double> source) =>
        SinewavePhase.Calculate(source, Period, true);
}

// The two handlers use the same phase with a fixed period. All inputs are
// binary64 and the filter taps are rational. Accumulating the short FIRs
// as integers makes a zero vector unambiguous without a noise threshold.
internal static class SinewavePhase
{
    private const int Size = 16;
    private static readonly (int I, int Q)[][] Weights =
        Enumerable.Range(0, Size).Select(BuildWeights).ToArray();

    // Compose the four-bar weighted average with one (I) or two (Q)
    // Hilbert filters. The first 15 bars have different boundary weights.
    private static (int I, int Q)[] BuildWeights(int bar)
    {
        int[] h = [962, 0, 5769, 0, -5769, 0, -962];
        var weights = new (int I, int Q)[bar + 1];
        void AddAverage(int lag, int i, int q)
        {
            // Missing filter inputs are zero. The average itself repeats
            // the first available price for dates before the first bar.
            if (lag > bar) return;
            for (int j = 0; j < 4; j++)
            {
                ref var pair = ref weights[Math.Min(lag + j, bar)];
                pair.I += i * (4 - j);
                pair.Q += q * (4 - j);
            }
        }
        for (int j = 0; j < h.Length; j += 2)
        {
            AddAverage(3 + j, h[j], 0);
            for (int k = 0; k < h.Length; k += 2)
                AddAverage(j + k, 0, h[j] * h[k]);
        }
        return weights;
    }

    // The direct Int128-to-double cast in the host runtime can lose low bits
    // of the high word. Split the magnitude before converting, without
    // subtracting nearly equal floating-point numbers for negative inputs.
    private static double ToDouble(Int128 value)
    {
        UInt128 magnitude = (UInt128)Int128.Abs(value);
        double high = (ulong)(magnitude >> 64);
        double result = high * 18446744073709551616d + (ulong)magnitude;
        return value < 0 ? -result : result;
    }

    internal static IList<double> Calculate(IList<double> source, int period, bool lead)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (period < 2) throw new ArgumentOutOfRangeException(nameof(period));
        // Remove the common positive scale. Q has one additional factor
        // (0.075 * period + 0.54) / 10000 = (15 * period + 108) / 2000000.
        long factor = 15L * period + 108;
        var result = new double[source.Count];
        Span<long> digits = stackalloc long[Size];
        Span<int> exponents = stackalloc int[Size];
        for (int t = 0; t < result.Length; t++)
        {
            double x = source[t];
            long bits = BitConverter.DoubleToInt64Bits(double.IsNaN(x) ? 0 : x);
            int exp = (int)(bits >> 52) & 2047;
            long significand = bits & ((1L << 52) - 1);
            if (exp != 0) significand += 1L << 52;
            digits[t & 15] = bits < 0 ? -significand : significand;
            exponents[t & 15] = Math.Max(1, exp);
            var weights = Weights[Math.Min(t, Size - 1)];
            int low = 2047, high = 0;
            for (int j = 0; j < weights.Length; j++)
            {
                int index = (t - j) & 15;
                if (digits[index] == 0) continue;
                low = Math.Min(low, exponents[index]);
                high = Math.Max(high, exponents[index]);
            }
            if (high == 0 || high == 2047)
            {
                result[t] = double.NaN;
                continue;
            }

            // 53 significand bits + 16 alignment bits + 31 coefficient bits
            // + 4 sum bits + 21 normalization bits fit in signed Int128.
            double i, q, sum;
            if (high - low <= 16 && factor <= 2_000_000)
            {
                Int128 u = 0, v = 0;
                for (int j = 0; j < weights.Length; j++)
                {
                    int index = (t - j) & 15;
                    long value = digits[index];
                    if (value == 0) continue;
                    Int128 aligned = (Int128)value << (exponents[index] - low);
                    u += aligned * weights[j].I;
                    v += aligned * weights[j].Q;
                }
                u *= 2_000_000;
                v *= factor;
                i = ToDouble(u);
                q = ToDouble(v);
                sum = ToDouble(u + v);
            }
            else
            {
                // Very different exponents or a large custom period.
                BigInteger u = 0, v = 0;
                for (int j = 0; j < weights.Length; j++)
                {
                    int index = (t - j) & 15;
                    if (digits[index] == 0) continue;
                    BigInteger aligned = (BigInteger)digits[index] << (exponents[index] - low);
                    u += aligned * weights[j].I;
                    v += aligned * weights[j].Q;
                }
                u *= 2_000_000;
                v *= factor;
                int shift = (int)Math.Max(0, Math.Max(u.GetBitLength(), v.GetBitLength()) - 900);
                double Scaled(BigInteger value) => (double)(BigInteger.Abs(value) >> shift) * value.Sign;
                i = Scaled(u);
                q = Scaled(v);
                sum = Scaled(u + v);
            }

            // sin(phi) = Q / radius, sin(phi + pi/4) = (I + Q) / (sqrt(2) * radius).
            // A zero vector has no phase. Mark the sample as missing.
            double radius = double.Hypot(i, q);
            result[t] = radius == 0 ? double.NaN :
                Math.Clamp(lead ? sum / (Math.Sqrt(2) * radius) : q / radius, -1, 1);
        }
        return result;
    }
}
