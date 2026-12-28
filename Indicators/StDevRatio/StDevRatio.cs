using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Standard Deviation Ratio", "Отношение стандартных отклонений")]
[HelperName("Standard Deviation Ratio", Language = Constants.En)]
[HelperName("Отношение стандартных отклонений", Language = Constants.Ru)]
[BlockDescription(nameof(StDevRatio))]
[BlockHelperDescription(nameof(StDevRatio), Constants.Ru)]
[BlockHelperDescription(nameof(StDevRatio), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StDevRatio : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("Numerator period", Constants.En)]
    [HelperName("Период числителя", Constants.Ru)]
    [BlockDescription(nameof(StDevRatio) + "." + nameof(ShortStDevPeriod))]
    [BlockHelperDescription(nameof(StDevRatio) + "." + nameof(ShortStDevPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevRatio) + "." + nameof(ShortStDevPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "ShortStDevPeriod", NotOptimized = false)]
    public int ShortStDevPeriod { get; set; } = 5;

    [HelperName("Denominator period", Constants.En)]
    [HelperName("Период знаменателя", Constants.Ru)]
    [BlockDescription(nameof(StDevRatio) + "." + nameof(LongStDevPeriod))]
    [BlockHelperDescription(nameof(StDevRatio) + "." + nameof(LongStDevPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevRatio) + "." + nameof(LongStDevPeriod), Constants.En)]
    [HandlerParameter(true, "50", Min = "10", Max = "100", Step = "1", EditorMin = "10", EditorMax = "100", Name = "LongStDevPeriod", NotOptimized = false)]
    public int LongStDevPeriod { get; set; } = 50;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(ShortStDevPeriod, 1, 30);
        int m = Math.Clamp(LongStDevPeriod, 10, 100);
        int length = Math.Max(n, m);
        var result = new double[source.Count];

        // Mirror the small ring so the last k prices are always contiguous.
        Span<double> window = stackalloc double[length * 2];
        Span<double> scales = stackalloc double[length * 2];
        int used = 0, pos = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                pos = used = 0;
                continue;
            }

            window[pos] = window[pos + length] = price;
            scales[pos] = scales[pos + length] = Scale(price);
            if (++pos == length) pos = 0;
            if (used < length) ++used;
            int start = pos + length - used;
            result[i] = Ratio(window.Slice(start, used), scales.Slice(start, used),
                Math.Min(n, used), Math.Min(m, used));
        }
        return result;
    }

    // Use decimal ticks only when every price survives the round trip.
    private static double Scale(double x)
    {
        for (double s = 1; s <= 1e12; s *= 10)
        {
            double ticks = x * s;
            if (Math.Abs(ticks) > 2e15) break;
            if (Math.Round(ticks) / s == x) return s;
        }
        return double.PositiveInfinity;
    }

    private static double Ratio(ReadOnlySpan<double> prices, ReadOnlySpan<double> scales, int n, int m)
    {
        if (m < 2) return double.NaN;
        double scale = 1, low = prices[0], high = low;
        for (int i = 0; i < prices.Length; i++)
        {
            if (prices[i] < low) low = prices[i];
            if (prices[i] > high) high = prices[i];
            if (scales[i] > scale) scale = scales[i];
        }
        if (low == high) return double.NaN;
        if (m == n) return 1;

        if (Math.Max(Math.Abs(low), Math.Abs(high)) * scale <= 2e15 && (high - low) * scale < 2e7)
        {
            // k*sum(d^2)-sum(d)^2 fits Int64 for k <= 100 and |d| <= 2*10^7.
            // Use one origin for both windows. The tick size cancels in the ratio.
            long origin = (long)Math.Round(low * scale);
            long sum = 0, squares = 0, shorter = 0;
            int first = Math.Min(n, m);
            for (int k = 1; k <= prices.Length; ++k)
            {
                long d = (long)Math.Round(prices[^k] * scale) - origin;
                sum += d;
                squares += d * d;
                if (k == first) shorter = k * squares - sum * sum;
            }
            long longer = prices.Length * squares - sum * sum;
            long a = n < m ? shorter : longer, b = n < m ? longer : shorter;
            if (b == 0) return double.NaN;
            if (a == 0) return 0;

            // Sample variance uses k-1, also during warm-up. Cross-multiply
            // before rounding: identical dispersions must yield exactly one.
            Int128 top = (Int128)a * (m * (m - 1));
            Int128 bottom = (Int128)b * (n * (n - 1));
            if (top == bottom) return 1;
            return Math.Sqrt((double)top / (double)bottom);
        }

        // For arbitrary numeric inputs each sample has its own power-of-two
        // scale. A large observation in one window must not erase the other.
        double denominator = Deviation(prices[^m..], out int e2);
        if (denominator == 0) return double.NaN;
        double numerator = Deviation(prices[^n..], out int e1);
        return Math.ScaleB(numerator / denominator, e1 - e2);
    }

    private static double Deviation(ReadOnlySpan<double> values, out int exponent)
    {
        double min = values[0], max = min;
        foreach (double x in values)
        {
            if (x < min) min = x;
            if (x > max) max = x;
        }
        exponent = 0;
        if (min == max) return 0;
        exponent = Math.ILogB(Math.Max(Math.Abs(min), Math.Abs(max)));
        double origin = Math.ScaleB(min, -exponent);
        double sum = 0, error = 0;
        foreach (double x in values)
            Add(ref sum, ref error, Math.ScaleB(x, -exponent) - origin);
        double mean = (sum + error) / values.Length;
        sum = error = 0;
        foreach (double x in values)
        {
            double d = (Math.ScaleB(x, -exponent) - origin) - mean;
            Add(ref sum, ref error, d * d);
        }
        return Math.Sqrt((sum + error) / (values.Length - 1));
    }

    private static void Add(ref double sum, ref double error, double term)
    {
        double next = sum + term;
        error += sum >= term ? (sum - next) + term : (term - next) + sum;
        sum = next;
    }
}
