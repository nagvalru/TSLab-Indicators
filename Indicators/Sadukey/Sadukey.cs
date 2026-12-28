using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Sadukey Trend Direction", "Направление движения (Sadukey)")]
[HelperName("Sadukey Trend Direction", Language = Constants.En)]
[HelperName("Направление движения (Sadukey)", Language = Constants.Ru)]
[BlockDescription(nameof(Sadukey))]
[BlockHelperDescription(nameof(Sadukey), Constants.Ru)]
[BlockHelperDescription(nameof(Sadukey), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Sadukey : IBar2DoubleHandler, IStreamHandler
{
    // Both filters use the same 66 weights on (OHLC4 + Close) / 2
    // and (OHLC4 + Open) / 2. Only the sign of their difference matters.
    // The common OHLC4 term cancels, as do the positive factors 1/2
    // and 1/100000000. The first coefficient belongs to the newest bar.
    private static ReadOnlySpan<int> Weights =>
    [
        11859648, 11781324, 11548308, 11166411, 10645106, 9997253,
        9238688, 8387751, 7464713, 6491178, 5489443, 4481833,
        3490071, 2534672, 1634375, 805678, 62421, -584512,
        -1127391, -1561738, -1886307, -2102974, -2216516, -2234315,
        -2165992, -2022973, -1818026, -1564777, -1277219, -969230,
        -654127, -344276, -50728, 217042, 451354, 646441,
        798513, 905725, 968091, 987326, 966639, 910488,
        824306, 714199, 586655, 448255, 305396, 164061,
        29596, -93445, -201426, -291701, -362661, -413703,
        -445206, -458437, -455457, -439006, -412379, -379323,
        -343966, -310850, -285188, -273508, -274361, 1018757
    ];

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var result = new double[bars.Count];
        var weights = Weights;
        int n = weights.Length, head = 0, count = 0;
        // Mirror the small ring to read a complete window without wrapping.
        Span<double> changes = stackalloc double[2 * n];
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            if (bar == null || !double.IsFinite(bar.Open) || !double.IsFinite(bar.Close))
            {
                result[i] = double.NaN;
                count = 0;
                continue;
            }

            head = head == 0 ? n - 1 : head - 1;
            changes[head] = changes[head + n] = bar.Close - bar.Open;
            if (++count < n)
            {
                result[i] = double.NaN;
                continue;
            }

            var window = changes.Slice(head, n);
            double sum = 0, magnitude = 0;
            for (int j = 0; j < weights.Length; j++)
            {
                double term = window[j] * weights[j];
                sum += term;
                magnitude += Math.Abs(term);
            }

            // A conservative bound for subtraction, multiplication and 66
            // additions. It selects a calculation method, never a zero band.
            if (magnitude == 0)
                result[i] = 0;
            else if (double.IsFinite(magnitude) && Math.Abs(sum) > 2e-14 * magnitude)
                result[i] = Math.Sign(sum);
            else
                result[i] = ExactSign(source, i);
        }
        return result;
    }

    private static int ExactSign(ISecurity source, int index)
    {
        var bars = source.Bars;
        BigInteger total = 0;
        for (int j = 0; j < Weights.Length; j++)
        {
            var bar = bars[index - j];
            if (bar.Close != bar.Open)
                total += (Units(bar.Close) - Units(bar.Open)) * Weights[j];
        }
        return total.Sign;
    }

    // Every finite double is an integer multiple of 2^-1074. Accumulating
    // those integers preserves a tie or a one-bit difference after cancellation.
    private static BigInteger Units(double price)
    {
        ulong bits = BitConverter.DoubleToUInt64Bits(price);
        int exponent = (int)((bits >> 52) & 2047);
        ulong mantissa = bits & ((1UL << 52) - 1);
        if (exponent != 0) mantissa |= 1UL << 52;
        BigInteger units = new BigInteger(mantissa) << Math.Max(0, exponent - 1);
        return price < 0 ? -units : units;
    }
}
