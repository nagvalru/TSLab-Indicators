using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Choppy Market Index (CMI)", "Индекс направленности движения (CMI)")]
[HelperName("Choppy Market Index (CMI)", Language = Constants.En)]
[HelperName("Индекс направленности движения (CMI)", Language = Constants.Ru)]
[BlockDescription(nameof(ChoppyMarketIndex))]
[BlockHelperDescription(nameof(ChoppyMarketIndex), Constants.Ru)]
[BlockHelperDescription(nameof(ChoppyMarketIndex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ChoppyMarketIndex : IStreamHandler
{
    [HelperName("CMI period", Constants.En)]
    [HelperName("Период CMI", Constants.Ru)]
    [BlockDescription(nameof(ChoppyMarketIndex) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "60", Min = "30", Max = "90", Step = "5", EditorMin = "30", EditorMax = "90")]
    public int Period { get; set; } = 60;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(ChoppyMarketIndex) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "3", Max = "15", Step = "1", EditorMin = "3", EditorMax = "15")]
    public int MaPeriod { get; set; } = 10;

    [HelperName("Smoothing method", Constants.En)]
    [HelperName("Метод сглаживания", Constants.Ru)]
    [BlockDescription(nameof(ChoppyMarketIndex) + "." + nameof(mamethod))]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(mamethod), Constants.Ru)]
    [BlockHelperDescription(nameof(ChoppyMarketIndex) + "." + nameof(mamethod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "8", Step = "1", EditorMin = "0", EditorMax = "8")]
    public int mamethod { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period, m = MaPeriod, method = mamethod;
        if (n is < 30 or > 90) throw new ArgumentOutOfRangeException(nameof(Period));
        if (m is < 3 or > 15) throw new ArgumentOutOfRangeException(nameof(MaPeriod));
        if (method is < 0 or > 8) throw new ArgumentOutOfRangeException(nameof(mamethod));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var result = new double[bars.Count];
        Array.Fill(result, double.NaN);

        // Maintain a decreasing queue of highs and an increasing queue of lows.
        // Each bar enters and leaves each queue at most once.
        Span<int> highs = stackalloc int[n], lows = stackalloc int[n];
        int h = 0, l = 0, hCount = 0, lCount = 0, start = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var b = bars[i];
            if (!double.IsFinite(b.High) || !double.IsFinite(b.Low) ||
                !double.IsFinite(b.Close) || b.Low > b.Close || b.High < b.Close)
            {
                Smooth(result, start + n, i, m, method);
                start = i + 1;
                h = l = hCount = lCount = 0;
                continue;
            }

            if (hCount > 0 && highs[h] <= i - n) { h = (h + 1) % n; hCount--; }
            if (lCount > 0 && lows[l] <= i - n) { l = (l + 1) % n; lCount--; }
            while (hCount > 0 && bars[highs[(h + hCount - 1) % n]].High <= b.High) hCount--;
            while (lCount > 0 && bars[lows[(l + lCount - 1) % n]].Low >= b.Low) lCount--;
            highs[(h + hCount++) % n] = i;
            lows[(l + lCount++) % n] = i;
            if (i - start < n) continue;

            // N close-to-close changes span N new candles. Include the starting
            // close (but not that candle's wicks) when a gap puts it outside them.
            double from = bars[i - n].Close;
            double top = Math.Max(from, bars[highs[h]].High);
            double bottom = Math.Min(from, bars[lows[l]].Low);
            double range = top - bottom;
            if (range == 0) result[i] = 0;
            else if (double.IsFinite(range)) result[i] = 100 * (Math.Abs(b.Close - from) / range);
            else result[i] = 100 * (Math.Abs(b.Close / 2 - from / 2) / (top / 2 - bottom / 2));
        }
        Smooth(result, start + n, result.Length, m, method);
        return result;
    }

    private static void Smooth(double[] values, int first, int end, int m, int method)
    {
        if (first >= end) return;
        // The selector in CMI has different codes than Moving Average by Method.
        // SMMA uses Wilder's recurrence. REMA uses the original lambda of one.
        ReadOnlySpan<int> codes = [0, 2, 22, 3, 7, 11, 18, 23, 5];
        var average = new AllAverages { MAType = codes[method], MaPeriod = m, MaParam1 = 1 };
        // For methods that require prior values, extend the first actual CMI
        // to the left in the unused warm-up area. The maximum pad is 19 < 30.
        // ZLEMA uses a zero seed, so apply it to deviations from the first CMI.
        int pad = method is 3 or 4 or 5 or 7 or 8 ? m + 4 : 0;
        double offset = method == 7 ? values[first] : 0;
        if (offset != 0)
            for (int i = first; i < end; i++) values[i] -= offset;
        Array.Fill(values, values[first], first - pad, pad);
        var input = new ArraySegment<double>(values, first - pad, end - first + pad);
        var output = average.Execute(input);
        Array.Fill(values, double.NaN, first - pad, pad);
        // Some averages overshoot. Only the unsmoothed ratio is bounded.
        for (int i = first; i < end; i++) values[i] = output[i - first + pad] + offset;
    }
}
