using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Simple Moving Average Spread (RAVI)", "Расхождение простых средних (RAVI)")]
[HelperName("Simple Moving Average Spread (RAVI)", Language = Constants.En)]
[HelperName("Расхождение простых средних (RAVI)", Language = Constants.Ru)]
[BlockDescription(nameof(RAVI))]
[BlockHelperDescription(nameof(RAVI), Constants.Ru)]
[BlockHelperDescription(nameof(RAVI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RAVI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("First SMA period", Constants.En)]
    [HelperName("Период первой SMA", Constants.Ru)]
    [BlockDescription(nameof(RAVI) + "." + nameof(Period1))]
    [BlockHelperDescription(nameof(RAVI) + "." + nameof(Period1), Constants.Ru)]
    [BlockHelperDescription(nameof(RAVI) + "." + nameof(Period1), Constants.En)]
    [HandlerParameter(true, "7", Min = "3", Max = "60", Step = "1", EditorMin = "3", EditorMax = "60", Name = "Period1", NotOptimized = false)]
    public int Period1 { get; set; } = 7;

    [HelperName("Second SMA period", Constants.En)]
    [HelperName("Период второй SMA", Constants.Ru)]
    [BlockDescription(nameof(RAVI) + "." + nameof(Period2))]
    [BlockHelperDescription(nameof(RAVI) + "." + nameof(Period2), Constants.Ru)]
    [BlockHelperDescription(nameof(RAVI) + "." + nameof(Period2), Constants.En)]
    [HandlerParameter(true, "65", Min = "20", Max = "120", Step = "1", EditorMin = "20", EditorMax = "120", Name = "Period2", NotOptimized = false)]
    public int Period2 { get; set; } = 65;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(Period1, 3, 60), m = Math.Clamp(Period2, 20, 120);
        int length = Math.Max(n, m);
        var result = new double[source.Count];

        // Both sums use the same binary unit. This avoids cumulative rounding
        // errors in a rolling SMA, notably at zero and at exact crossovers.
        Span<Int128> ring = stackalloc Int128[120];
        Int128 first = 0, second = 0;
        int filled = 0, valid = 0, next = 0, unit = -1;
        for (int i = 0; i < result.Length; ++i)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                result[i] = double.NaN;
                valid = filled = next = 0;
                unit = -1;
                first = second = 0;
                continue;
            }

            // A 53-bit significand shifted by at most 58 bits leaves room
            // for two factors of up to 120 and a signed subtraction.
            long mantissa = Split(x, out int power);
            if (mantissa != 0 && unit < 0) unit = Math.Max(0, power - 29);
            if (mantissa != 0 && (uint)(power - unit) > 58)
            {
                unit = Math.Max(0, power - 29);
                first = second = 0;
                filled = next = 0;
            }
            Int128 value = (Int128)mantissa << (power - unit);
            if (filled >= n) first -= ring[next >= n ? next - n : next + length - n];
            if (filled >= m) second -= ring[next >= m ? next - m : next + length - m];
            first += value;
            second += value;
            ring[next] = value;
            if (++next == length) next = 0;
            if (filled < length) ++filled;
            if (valid < length) ++valid;

            // Partial windows use the observations available since the last gap.
            int a = Math.Min(valid, n), b = Math.Min(valid, m);
            if (filled < valid)
            {
                // A scale change need not discard older prices still in either window.
                result[i] = WideSpread(source, i, a, b);
                continue;
            }
            Int128 basis = second * a;
            result[i] = basis == 0 ? double.NaN : 100.0 * (double)(first * b - basis) / (double)basis;
        }
        return result;
    }

    // x = mantissa * 2^(power - 1074), including subnormal values.
    private static long Split(double x, out int power)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        power = (int)(bits >> 52) & 2047;
        long mantissa = bits & ((1L << 52) - 1);
        if (power > 0)
        {
            mantissa |= 1L << 52;
            --power;
        }
        return bits < 0 ? -mantissa : mantissa;
    }

    // Only needed while magnitudes outside the common scale share a window.
    private static double WideSpread(IList<double> source, int index, int a, int b)
    {
        BigInteger first = 0, second = 0;
        for (int j = 0; j < Math.Max(a, b); ++j)
        {
            long mantissa = Split(source[index - j], out int power);
            BigInteger term = (BigInteger)mantissa << power;
            if (j < a) first += term;
            if (j < b) second += term;
        }
        if (second.IsZero) return double.NaN;
        BigInteger basis = second * a;
        BigInteger delta = 100 * (first * b - basis);
        int xShift = Math.Max(0, (int)BigInteger.Abs(delta).GetBitLength() - 64);
        int yShift = Math.Max(0, (int)BigInteger.Abs(basis).GetBitLength() - 64);
        return Math.ScaleB((double)(delta >> xShift) / (double)(basis >> yShift), xShift - yShift);
    }
}
