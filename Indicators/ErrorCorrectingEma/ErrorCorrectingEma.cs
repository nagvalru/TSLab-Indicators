using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Error-Correcting EMA (EC)", "EMA с коррекцией ошибки (EC)")]
[HelperName("Error-Correcting EMA (EC)", Language = Constants.En)]
[HelperName("EMA с коррекцией ошибки (EC)", Language = Constants.Ru)]
[BlockDescription(nameof(ErrorCorrectingEma))]
[BlockHelperDescription(nameof(ErrorCorrectingEma), Constants.Ru)]
[BlockHelperDescription(nameof(ErrorCorrectingEma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ErrorCorrectingEma : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ErrorCorrectingEma) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(ErrorCorrectingEma) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(ErrorCorrectingEma) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "100", Step = "1", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 20;

    [HelperName("Gain limit", Constants.En)]
    [HelperName("Предел усиления", Constants.Ru)]
    [BlockDescription(nameof(ErrorCorrectingEma) + "." + nameof(GainLimit))]
    [BlockHelperDescription(nameof(ErrorCorrectingEma) + "." + nameof(GainLimit), Constants.Ru)]
    [BlockHelperDescription(nameof(ErrorCorrectingEma) + "." + nameof(GainLimit), Constants.En)]
    [HandlerParameter(true, "50", Min = "1", Max = "100", Step = "1", Name = "GainLimit", NotOptimized = false)]
    public int GainLimit { get; set; } = 50;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int n = Math.Clamp(Length, 1, 100);
        int limit = Math.Clamp(GainLimit, 1, 100);
        var output = new double[source.Count];
        int start = 0;
        for (int i = 0; i <= output.Length; i++)
        {
            if (i < output.Length && double.IsFinite(source[i])) continue;
            if (i > start) Calculate(source, output, start, i, n, limit);
            if (i < output.Length) output[i] = double.NaN;
            start = i + 1;
        }
        return output;
    }

    private static void Calculate(IList<double> x, double[] output, int first, int end, int n, int limit)
    {
        output[first] = x[first];
        if (n == 1)
        {
            for (int i = first + 1; i < end; i++) output[i] = x[i];
            return;
        }

        // Track the two differences from the price, rather than subtracting
        // nearly equal price levels when selecting a gain.
        int b = 5 * (n - 1), d = 5 * (n + 1);
        double m = 0, e = 0, amplification = 1;
        for (int i = first + 1; i < end; i++)
        {
            double move = x[i] - x[i - 1];
            double gap = e + move;                    // price - previous EC
            m = (m + move) * (n - 1) / (n + 1);       // price - current EMA
            // At gain k/10 the error is ((b-k)*gap + 10*m)/d.
            // Choose the closest allowed integer, breaking ties downwards.
            double optimum = gap == 0 ? 0 : b + 10 * m / gap;
            int k = (int)Math.Ceiling(Math.Clamp(optimum, -limit, limit) - 0.5);
            e = ((b - k) * gap + 10 * m) / d;
            amplification = Math.Max(1, amplification * Math.Abs(b - k) / d);
            if (!double.IsFinite(e) || amplification > 256)
            {
                // Short periods and long runs of equal prices can multiply
                // roundoff at every bar. Replay the state with extra bits.
                // Keep all values already returned for shorter prefixes.
                PreciseTail(x, output, first, i, end, n, limit);
                return;
            }
            output[i] = x[i] - e;
        }
    }

    // On a plateau the multiplier of the preceding error can exceed one
    // for many bars. Reuse two fixed-point buffers instead of allocating
    // a series of increasingly large BigInteger temporaries on each bar.
    // Extra fractional words let us replay a longer ill-conditioned run.
    private const int Shift = 30;
    private const long Unit = 1L << Shift;
    private const int Point = 36; // 1080 integer bits, including headroom
    private const int PriceWords = 74; // includes subnormal doubles

    private static void PreciseTail(IList<double> x, double[] output, int first, int writeFrom,
                                    int end, int n, int limit)
    {
        int b = 5 * (n - 1), d = 5 * (n + 1);
        var previous = new long[PriceWords];
        var price = new long[PriceWords];
        for (int extra = 12; writeFrom < end; extra = checked(extra * 2))
        {
            var m = new long[PriceWords + extra];
            var e = new long[m.Length];
            Load(x[first], previous);
            double lostBits = 0;
            for (int i = first + 1; i < end; i++)
            {
                Load(x[i], price);
                for (int j = 0; j < PriceWords; j++)
                {
                    long move = price[j] - previous[j];
                    m[j] += move;
                    e[j] += move;
                }
                (previous, price) = (price, previous);
                Divide(m, n - 1, m, 0, n + 1);
                int k = Nearest(e, m, b, limit);
                Divide(e, b - k, m, 10, d);
                lostBits = Math.Max(0, lostBits + Math.Log2((double)Math.Abs(b - k) / d));
                if (lostBits > extra * Shift - 96) break;
                if (i >= writeFrom)
                {
                    output[i] = Difference(previous, e);
                    writeFrom = i + 1;
                }
            }
        }
    }

    private static void Load(double value, long[] digits)
    {
        Array.Clear(digits);
        if (value == 0) return;
        int word = (int)Math.Floor(Math.ILogB(value) / (double)Shift);
        double scaled = Math.ScaleB(value, -word * Shift);
        for (int i = Point - 1 - word; scaled != 0; i++)
        {
            digits[i] = (long)scaled;
            scaled = (scaled - digits[i]) * Unit;
        }
    }

    // Most significant digit first. Each digit is signed so negative
    // differences need no separate sign adjustment. A move can add two
    // units per digit; all products and carries still fit in a long.
    private static void Divide(long[] a, int u, long[] b, int v, int divisor)
    {
        long remainder = 0;
        for (int j = 0; j < a.Length; ++j)
        {
            long sum = remainder * Unit + u * a[j] + v * b[j];
            a[j] = sum / divisor;
            remainder = sum - a[j] * divisor;
        }
        long carry = 0;
        for (int j = a.Length - 1; j >= 0; --j)
        {
            long digit = a[j] + carry;
            carry = digit / Unit;
            a[j] = digit - carry * Unit;
        }
    }

    // Test which side of a half-integer the best coefficient lies on.
    // A lower digit of the gap has magnitude < 3*Unit and that of m < Unit.
    private static int Sign(long[] gap, int u, long[] m, int v)
    {
        long bound = 3L * Math.Abs(u) + Math.Abs(v);
        long value = 0;
        for (int j = 0; j < gap.Length; j++)
        {
            value = value * Unit + u * gap[j] + v * m[j];
            if (Math.Abs(value) > bound) break;
        }
        return Math.Sign(value);
    }

    private static int Nearest(long[] gap, long[] m, int b, int limit)
    {
        int sign = Sign(gap, 1, m, 0);
        if (sign == 0) return 0;
        int low = -limit, high = limit;
        while (low < high)
        {
            int mid = low + (high - low) / 2;
            if (sign * Sign(gap, 2 * (b - mid) - 1, m, 20) <= 0) high = mid;
            else low = mid + 1;
        }
        return low;
    }

    private static double Difference(long[] price, long[] e)
    {
        long lead = 0;
        int j = 0;
        for (; j < e.Length && Math.Abs(lead) < 4; j++)
            lead = lead * Unit + (j < price.Length ? price[j] : 0) - e[j];
        double value = lead;
        int last = Math.Min(j + 3, e.Length);
        for (; j < last; j++)
            value = value * Unit + ((j < price.Length ? price[j] : 0) - e[j]);
        return Math.ScaleB(value, (Point - j) * Shift);
    }
}
