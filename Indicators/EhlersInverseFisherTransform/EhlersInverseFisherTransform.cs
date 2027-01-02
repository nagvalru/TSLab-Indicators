using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Inverse Fisher Transform", "Обратное преобразование Фишера Элерса")]
[HelperName("Ehlers Inverse Fisher Transform", Language = Constants.En)]
[HelperName("Обратное преобразование Фишера Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersInverseFisherTransform))]
[BlockHelperDescription(nameof(EhlersInverseFisherTransform), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersInverseFisherTransform), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersInverseFisherTransform : IStreamHandler
{
    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "200", Step = "1", EditorMin = "1", Name = "Period")]
    public int Period { get; set; } = 9;

    [HelperName("Scale", Constants.En)]
    [HelperName("Масштаб", Constants.Ru)]
    [BlockDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Scale))]
    [BlockHelperDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Scale), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersInverseFisherTransform) + "." + nameof(Scale), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "-1", Max = "1", Step = "0.1", Name = "Scale")]
    public double Scale { get; set; } = 0.1;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        double scale = Scale;
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(Period));
        if (!double.IsFinite(scale)) throw new ArgumentOutOfRangeException(nameof(Scale));

        var result = new double[source.Count];
        if (scale == 0) return result;

        // Keep exact rolling sums. Each non-missing sample enters with weight N,
        // loses one unit of weight per bar and leaves at zero, even across gaps.
        // Choose a binary unit from the first nonzero sample, leaving room for
        // smaller values. Reserve enough high bits for all N weights combined.
        int bits = 126 - 2 * (System.Numerics.BitOperations.Log2((uint)period) + 1);
        double limit = Math.ScaleB(1, bits);
        int unit = 0, count = 0;
        bool initialized = false;
        long divisor = 0;
        Int128 sum = 0, weighted = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double current = source[i];
            if (!initialized && double.IsFinite(current) && current != 0)
            {
                unit = Math.Max(-1074, Math.ILogB(Math.Abs(current)) - Math.Min(72, bits - 2));
                initialized = true;
            }
            double ticks = double.IsFinite(current) ? Math.ScaleB(current, -unit) : 0;
            if (Math.Abs(ticks) >= limit || ticks != Math.Truncate(ticks) ||
                (ticks == 0 && current != 0 && double.IsFinite(current)))
            {
                // A wider range requires more bits. Switch once, keeping the prefix.
                ContinueWide(source, result, i, period, scale, unit, sum, weighted, count, divisor);
                return result;
            }

            weighted -= sum;
            divisor -= count;
            if (i >= period && double.IsFinite(source[i - period]))
            {
                sum -= (Int128)Math.ScaleB(source[i - period], -unit);
                --count;
            }
            if (double.IsFinite(current))
            {
                sum += (Int128)ticks;
                weighted += (Int128)ticks * period;
                divisor += period;
                ++count;
            }
            if (divisor > 0)
                result[i] = Transform((double)weighted, unit, divisor, scale);
        }
        return result;
    }

    // Multiply normalized mantissas before restoring their combined exponent.
    // Avoid both a spurious infinity and loss of a tiny average before scaling.
    private static double Transform(double sum, int unit, long divisor, double scale)
    {
        if (sum == 0) return 0;
        int exponent = Math.ILogB(Math.Abs(scale));
        double value = sum / divisor * Math.ScaleB(scale, -exponent);
        return Math.Tanh(Math.ScaleB(value, unit + exponent));
    }

    // Every finite double is an integer multiple of 2^-1074.
    private static System.Numerics.BigInteger Units(double x)
    {
        long bits = BitConverter.DoubleToInt64Bits(x);
        int exponent = (int)((bits >> 52) & 2047);
        long mantissa = bits & ((1L << 52) - 1);
        if (exponent != 0) mantissa |= 1L << 52;
        return new System.Numerics.BigInteger(bits < 0 ? -mantissa : mantissa) << Math.Max(0, exponent - 1);
    }

    private static void ContinueWide(IList<double> source, double[] result, int start, int period,
        double scale, int unit, Int128 oldSum, Int128 oldWeighted, int count, long divisor)
    {
        System.Numerics.BigInteger sum = (System.Numerics.BigInteger)oldSum << (unit + 1074);
        System.Numerics.BigInteger weighted = (System.Numerics.BigInteger)oldWeighted << (unit + 1074);
        for (int i = start; i < result.Length; ++i)
        {
            weighted -= sum;
            divisor -= count;
            if (i >= period && double.IsFinite(source[i - period]))
            {
                sum -= Units(source[i - period]);
                --count;
            }
            if (double.IsFinite(source[i]))
            {
                var value = Units(source[i]);
                sum += value;
                weighted += value * period;
                divisor += period;
                ++count;
            }
            if (weighted.IsZero) continue;
            var magnitude = System.Numerics.BigInteger.Abs(weighted);
            int shift = Math.Max(0, (int)magnitude.GetBitLength() - 63);
            var high = (long)(magnitude >> shift);
            result[i] = Transform(weighted.Sign * (double)high, shift - 1074, divisor, scale);
        }
    }
}
