using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Normalized Standard Deviation", "Нормированное стандартное отклонение")]
[HelperName("Normalized Standard Deviation", Language = Constants.En)]
[HelperName("Нормированное стандартное отклонение", Language = Constants.Ru)]
[BlockDescription(nameof(StDevNrm))]
[BlockHelperDescription(nameof(StDevNrm), Constants.Ru)]
[BlockHelperDescription(nameof(StDevNrm), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StDevNrm : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("Deviation period", Constants.En)]
    [HelperName("Период отклонения", Constants.Ru)]
    [BlockDescription(nameof(StDevNrm) + "." + nameof(StdPeriod))]
    [BlockHelperDescription(nameof(StDevNrm) + "." + nameof(StdPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevNrm) + "." + nameof(StdPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "StdPeriod", NotOptimized = false)]
    public int StdPeriod { get; set; } = 10;

    [HelperName("Comparison period", Constants.En)]
    [HelperName("Период сравнения", Constants.Ru)]
    [BlockDescription(nameof(StDevNrm) + "." + nameof(NormalizationPeriod))]
    [BlockHelperDescription(nameof(StDevNrm) + "." + nameof(NormalizationPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevNrm) + "." + nameof(NormalizationPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "NormalizationPeriod", NotOptimized = false)]
    public int NormalizationPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(StdPeriod, 1, 30);
        int length = Math.Clamp(NormalizationPeriod, 1, 30);
        var result = new double[source.Count];
        Span<double> raw = stackalloc double[period];
        Span<double> scales = stackalloc double[period];
        Span<double> deviations = stackalloc double[length];
        int used = 0, pos = 0, size = 0, next = 0;

        for (int i = 0; i < result.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                used = pos = size = next = 0;
                continue;
            }

            // The first observation has zero dispersion. With either period
            // equal to one, every comparison has zero width.
            if (period == 1 || length == 1)
            {
                result[i] = 50;
                continue;
            }

            raw[pos] = value;
            scales[pos] = PriceScale(value);
            if (++pos == period) pos = 0;
            if (used < period) ++used;
            double current = used == 1 ? 0 : SampleDeviation(raw[..used], scales[..used]);

            deviations[next] = current;
            if (++next == length) next = 0;
            if (size < length) ++size;
            double low = current, high = current;
            foreach (double x in deviations[..size])
            {
                if (x < low) low = x;
                if (x > high) high = x;
            }
            // Flat ranges have no rank. Use the midpoint on the 0..100 scale.
            // Divide first so that a new extreme reaches the endpoint exactly.
            result[i] = high == low ? 50 : 100 * ((current - low) / (high - low));
        }
        return result;
    }

    // A quoted price can be expressed in integer ticks if it round-trips.
    // The limit leaves room for exact rounding after scaling every price.
    private static double PriceScale(double price)
    {
        for (double scale = 1; scale <= 1e10; scale *= 10)
        {
            double ticks = price * scale;
            if (Math.Abs(ticks) > 2e15) break;
            if (Math.Round(ticks) / scale == price) return scale;
        }
        return double.PositiveInfinity;
    }

    private static double SampleDeviation(ReadOnlySpan<double> prices, ReadOnlySpan<double> scales)
    {
        double min = prices[0], max = min, scale = 1;
        for (int i = 0; i < prices.Length; i++)
        {
            if (prices[i] < min) min = prices[i];
            if (prices[i] > max) max = prices[i];
            if (scales[i] > scale) scale = scales[i];
        }
        if (min == max) return 0;
        if (Math.Max(Math.Abs(min), Math.Abs(max)) * scale > 2e15 ||
            (max - min) * scale >= 1e8)
            return WideDeviation(prices);

        // At most 30 offsets of up to 10^8 ticks: both n * squares and
        // sum * sum fit in Int64. Reordering the prices cannot alter them.
        long origin = (long)Math.Round(min * scale);
        long sum = 0, squares = 0;
        foreach (double value in prices)
        {
            long d = (long)Math.Round(value * scale) - origin;
            sum += d;
            squares += d * d;
        }
        int n = prices.Length;
        // TSLab uses the sample divisor n - 1 even during warm-up.
        // Halving every deviation leaves the rank unchanged and also
        // accommodates opposite extreme doubles in the scaled path.
        return 0.5 * Math.Sqrt((n * squares - sum * sum) / (n * (n - 1) * scale * scale));
    }

    private static bool TryPrice(double value, out decimal price)
    {
        // Only use a decimal price when it round-trips. The bounds leave
        // room for the products of 30 differences and for their squares.
        price = 0;
        if (Math.Abs(value) > 1e12) return false;
        price = (decimal)value;
        return price.Scale <= 13 && (double)price == value;
    }

    private static double WideDeviation(ReadOnlySpan<double> raw)
    {
        Span<decimal> prices = stackalloc decimal[raw.Length];
        for (int i = 0; i < raw.Length; i++)
            if (!TryPrice(raw[i], out prices[i])) return ScaledDeviation(raw);

        // Work in offsets from the minimum. Identical sets of quoted prices
        // must not give alternating 0 and 100 as their order changes.
        decimal origin = prices[0];
        foreach (decimal value in prices)
            if (value < origin) origin = value;
        decimal sum = 0, squares = 0;
        foreach (decimal value in prices)
        {
            decimal d = value - origin;
            sum += d;
            squares += d * d;
        }
        int n = prices.Length;
        return 0.5 * Math.Sqrt((double)(n * squares - sum * sum) / (n * (n - 1)));
    }

    // Numeric series can have exponents outside the decimal price range.
    // Scale by a power of two and compensate both sums. Recompute from the
    // short window so an old outlier cannot leave a permanent residual.
    private static double ScaledDeviation(ReadOnlySpan<double> prices)
    {
        double origin = prices[0], largest = origin;
        foreach (double x in prices)
        {
            if (x < origin) origin = x;
            if (x > largest) largest = x;
        }
        if (origin == largest) return 0;
        int exponent = Math.ILogB(Math.Max(Math.Abs(origin), Math.Abs(largest)));
        origin = Math.ScaleB(origin, -exponent);
        double sum = 0, error = 0;
        foreach (double x in prices)
            Add(ref sum, ref error, Math.ScaleB(x, -exponent) - origin);
        double mean = (sum + error) / prices.Length;
        sum = error = 0;
        foreach (double x in prices)
        {
            double d = (Math.ScaleB(x, -exponent) - origin) - mean;
            Add(ref sum, ref error, d * d);
        }
        double sd = Math.Sqrt((sum + error) / (prices.Length - 1));
        return Math.ScaleB(sd, exponent - 1);
    }

    private static void Add(ref double sum, ref double error, double term)
    {
        double next = sum + term;
        error += sum >= term ? (sum - next) + term : (term - next) + sum;
        sum = next;
    }
}
