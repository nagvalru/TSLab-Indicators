using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Average of Interval Highs", "Среднее максимумов по интервалам")]
[HelperName("Average of Interval Highs", Language = Constants.En)]
[HelperName("Среднее максимумов по интервалам", Language = Constants.Ru)]
[BlockDescription(nameof(TSI))]
[BlockHelperDescription(nameof(TSI), Constants.Ru)]
[BlockHelperDescription(nameof(TSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TSI : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Number of intervals", Constants.En)]
    [HelperName("Число интервалов", Constants.Ru)]
    [BlockDescription(nameof(TSI) + "." + nameof(IntervalCount))]
    [BlockHelperDescription(nameof(TSI) + "." + nameof(IntervalCount), Constants.Ru)]
    [BlockHelperDescription(nameof(TSI) + "." + nameof(IntervalCount), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "20", Step = "2", EditorMin = "2", EditorMax = "20", Name = "IntervalCount", NotOptimized = false)]
    public int IntervalCount { get; set; } = 10;

    [HelperName("Bars per interval", Constants.En)]
    [HelperName("Баров в интервале", Constants.Ru)]
    [BlockDescription(nameof(TSI) + "." + nameof(IntervalSize))]
    [BlockHelperDescription(nameof(TSI) + "." + nameof(IntervalSize), Constants.Ru)]
    [BlockHelperDescription(nameof(TSI) + "." + nameof(IntervalSize), Constants.En)]
    [HandlerParameter(true, "6", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "IntervalSize", NotOptimized = false)]
    public int IntervalSize { get; set; } = 6;

    public IList<double> Execute(ISecurity source)
    {
        IList<double> high = source.HighPrices;
        if (high.Count == 0) return Array.Empty<double>();
        int size = Math.Clamp(IntervalSize, 2, 20);
        int count = Math.Clamp(IntervalCount, 2, 20);
        int window = count * size;
        var result = new double[high.Count];

        // Only the last window of rolling highs is needed. Sampling it
        // every 'size' bars gives disjoint groups ending at the current bar.
        Span<double> peaks = stackalloc double[window];
        for (int i = 0; i < result.Length; ++i)
        {
            double peak = double.NegativeInfinity;
            int first = Math.Max(0, i - size + 1);
            for (int j = first; j <= i; ++j)
            {
                double x = high[j];
                if (!double.IsFinite(x))
                {
                    peak = double.NaN;
                    break;
                }
                if (x > peak) peak = x;
            }
            peaks[i % window] = peak;

            int used = Math.Min(count, i / size + 1);
            result[i] = Average(peaks, i % window, size, used);
        }
        return result;
    }

    private static double Average(ReadOnlySpan<double> peaks, int index, int size, int used)
    {
        double min = peaks[index], max = min;
        double sum = 0, correction = 0;
        int shift = 0;
        for (int k = 0; k < used; ++k)
        {
            double x = peaks[index];
            if (!double.IsFinite(x)) return double.NaN;
            min = Math.Min(min, x);
            max = Math.Max(max, x);

            // There are at most 20 terms. A common binary scale prevents
            // overflow without rounding ordinary prices to a fixed precision.
            if (shift == 0 && Math.Abs(x) > double.MaxValue / 32)
            {
                shift = 5;
                sum /= 32;
                correction /= 32;
            }
            if (shift != 0) x /= 32;
            double next = sum + x;
            correction += Math.Abs(sum) >= Math.Abs(x) ? (sum - next) + x : (x - next) + sum;
            sum = next;
            index -= size;
            if (index < 0) index += peaks.Length;
        }

        // Preserve equality in strict price comparisons on a flat series.
        if (min == max) return min;
        if (Math.Abs(sum) < 1e-290 && Math.Abs(correction) < 1e-290)
            return Math.Clamp(Math.ScaleB((Math.ScaleB(sum, 256) + Math.ScaleB(correction, 256)) / used, shift - 256), min, max);
        double mean = sum / used;
        mean += (Math.FusedMultiplyAdd(-mean, used, sum) + correction) / used;
        return Math.Clamp(shift == 0 ? mean : mean * 32, min, max);
    }
}
