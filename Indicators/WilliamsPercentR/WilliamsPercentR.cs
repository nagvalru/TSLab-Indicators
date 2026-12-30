using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Williams Percent Range (%R)", "Процентный диапазон Вильямса (%R)")]
[HelperName("Williams Percent Range (%R)", Language = Constants.En)]
[HelperName("Процентный диапазон Вильямса (%R)", Language = Constants.Ru)]
[BlockDescription(nameof(WilliamsPercentR))]
[BlockHelperDescription(nameof(WilliamsPercentR), Constants.Ru)]
[BlockHelperDescription(nameof(WilliamsPercentR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WilliamsPercentR : IStreamHandler
{
    [HelperName("%R period", Constants.En)]
    [HelperName("Период %R", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentR) + "." + nameof(WPRPeriod))]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(WPRPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(WPRPeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "WPRPeriod")]
    public int WPRPeriod { get; set; } = 14;

    [HelperName("Close smoothing", Constants.En)]
    [HelperName("Сглаживание цены", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentR) + "." + nameof(preSmooth))]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(preSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(preSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "3", Max = "50", Step = "1", EditorMin = "0", EditorMax = "50", Name = "preSmooth")]
    public int preSmooth { get; set; } = 0;

    [HelperName("%R smoothing", Constants.En)]
    [HelperName("Сглаживание %R", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentR) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "3", Max = "50", Step = "1", EditorMin = "0", EditorMax = "50", Name = "postSmooth")]
    public int postSmooth { get; set; } = 0;

    [HelperName("%R smoothing phase", Constants.En)]
    [HelperName("Фаза сглаживания %R", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentR) + "." + nameof(postSmoothPhase))]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(postSmoothPhase), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentR) + "." + nameof(postSmoothPhase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "25", EditorMin = "-100", EditorMax = "100", Name = "postSmoothPhase")]
    public int postSmoothPhase { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = WPRPeriod, before = preSmooth, after = postSmooth, phase = postSmoothPhase;
        if (period is < 3 or > 50) throw new ArgumentOutOfRangeException(nameof(WPRPeriod));
        if (before is < 0 or > 50) throw new ArgumentOutOfRangeException(nameof(preSmooth));
        if (after is < 0 or > 50) throw new ArgumentOutOfRangeException(nameof(postSmooth));
        if (phase is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(postSmoothPhase));

        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        if (high.Count != close.Count || low.Count != close.Count)
            throw new ArgumentException("OHLC series lengths must match.", nameof(source));

        var result = new double[close.Count];
        Span<int> maxima = stackalloc int[period];
        Span<int> minima = stackalloc int[period];
        int start = 0;
        for (int i = 0; i <= result.Length; i++)
        {
            if (i < result.Length)
            {
                double h = high[i], l = low[i], c = close[i];
                if (double.IsFinite(h) && double.IsFinite(l) && c >= l && c <= h)
                {
                    result[i] = c;
                    continue;
                }
                result[i] = double.NaN;
            }

            // A gap restarts both filters and the high/low window. Each pass
            // reuses the result array, leaving the source prices untouched.
            Span<double> run = result.AsSpan(start, i - start);
            Smooth(run, before, 100);
            int hStart = 0, lStart = 0, hCount = 0, lCount = 0;
            for (int j = start; j < i; j++)
            {
                double top = Push(high, j, maxima, ref hStart, ref hCount, true);
                double bottom = Push(low, j, minima, ref lStart, ref lCount, false);
                result[j] = Position(top, bottom, result[j]);
            }
            Smooth(run, after, phase);
            start = i + 1;
        }
        return result;
    }

    private static double Position(double high, double low, double price)
    {
        // With no price range, neither side dominates. Never divide the
        // difference from a lagging JMA by an artificial price increment.
        if (high == low) return -50;
        if (double.IsInfinity(high - low) || double.IsInfinity(price - high))
        {
            high *= 0.5;
            low *= 0.5;
            price *= 0.5;
        }
        // A smoothed close may lie outside the current range. Preserve it.
        return (price - high) / (high - low) * 100;
    }

    private static void Smooth(Span<double> data, int length, int phase)
    {
        if (length == 0 || data.Length <= length + 60) return;
        // Exact constant prefixes must remain constant even when floating
        // point rounding in the recursive filter would move them slightly.
        int flat = 1;
        while (flat < data.Length && data[flat] == data[0]) flat++;
        if (flat == data.Length) return;
        PhaseSmoother.Apply(data, length, phase, seedBars: 0);
        if (flat > length + 60) data[..flat].Fill(data[0]);
    }

    // Each index enters and leaves a monotone queue at most once.
    // Until the window fills, the front is the extreme since the last gap.
    private static double Push(IList<double> prices, int index, Span<int> queue,
        ref int first, ref int count, bool maximum)
    {
        int n = queue.Length;
        if (count > 0 && queue[first] <= index - n)
        {
            first = (first + 1) % n;
            count--;
        }
        double value = prices[index];
        while (count > 0)
        {
            double tail = prices[queue[(first + count - 1) % n]];
            if (maximum ? tail > value : tail < value) break;
            count--;
        }
        queue[(first + count) % n] = index;
        count++;
        return prices[queue[first]];
    }
}
