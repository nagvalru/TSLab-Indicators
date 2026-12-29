using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Vertical Horizontal Filter (VHF)", "Фильтр направленного движения (VHF)")]
[HelperName("Vertical Horizontal Filter (VHF)", Language = Constants.En)]
[HelperName("Фильтр направленного движения (VHF)", Language = Constants.Ru)]
[BlockDescription(nameof(VHF))]
[BlockHelperDescription(nameof(VHF), Constants.Ru)]
[BlockHelperDescription(nameof(VHF), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VHF : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(VHF) + "." + nameof(N))]
    [BlockHelperDescription(nameof(VHF) + "." + nameof(N), Constants.Ru)]
    [BlockHelperDescription(nameof(VHF) + "." + nameof(N), Constants.En)]
    [HandlerParameter(true, "28", Min = "10", Max = "30", Step = "1", EditorMin = "10", EditorMax = "30", Name = "N", NotOptimized = false)]
    public int N { get; set; } = 28;

    public IList<double> Execute(ISecurity source)
    {
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        int period = Math.Clamp(N, 10, 30);
        var result = new double[bars.Count];
        Array.Fill(result, double.NaN);

        // Only the close of the bar preceding the window is needed.
        // Store each observation once. Summing at most 30 nonnegative moves
        // afresh avoids leaving a rounding residue when a large move expires.
        Span<double> highs = stackalloc double[period];
        Span<double> lows = stackalloc double[period];
        Span<double> moves = stackalloc double[period];
        double previous = double.NaN;
        int valid = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            int slot = i % period;
            highs[slot] = high;
            lows[slot] = low;
            moves[slot] = Math.Abs(close - previous);
            bool complete = double.IsFinite(high) && double.IsFinite(low) && high >= low
                && double.IsFinite(close) && double.IsFinite(previous);
            previous = close;
            valid = complete ? valid + 1 : 0;
            if (valid < period) continue;

            // Accumulate in time order, independent of the history start.
            double top = high, bottom = low, distance = 0;
            int k = slot;
            for (int j = 0; j < period; ++j)
            {
                if (++k == period) k = 0;
                if (highs[k] > top) top = highs[k];
                if (lows[k] < bottom) bottom = lows[k];
                distance += moves[k];
            }

            // An unchanged close makes the ratio undefined even with wicks.
            if (distance == 0) continue;
            double range = top - bottom;
            if (!double.IsFinite(range) || !double.IsFinite(distance))
            {
                // For 30 moves between opposite finite extremes a common
                // power-of-two scale of 1/64 keeps both quantities finite.
                range = top / 64 - bottom / 64;
                distance = 0;
                for (int j = i - period + 1; j <= i; ++j)
                    distance += Math.Abs(bars[j].Close / 64 - bars[j - 1].Close / 64);
            }
            double value = range / distance;
            // Wicks can make the high-low range exceed the close-to-close path.
            if (double.IsFinite(value)) result[i] = value;
        }
        return result;
    }
}
