using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Low to Close as a Percentage of ATR", "От минимума до закрытия в % ATR")]
[HelperName("Low to Close as a Percentage of ATR", Language = Constants.En)]
[HelperName("От минимума до закрытия в % ATR", Language = Constants.Ru)]
[BlockDescription(nameof(CloseAboveLowAtr))]
[BlockHelperDescription(nameof(CloseAboveLowAtr), Constants.Ru)]
[BlockHelperDescription(nameof(CloseAboveLowAtr), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CloseAboveLowAtr : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(CloseAboveLowAtr) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100")]
    public int Period { get; set; } = 10;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(CloseAboveLowAtr) + "." + nameof(smooth))]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20")]
    public int smooth { get; set; } = 0;

    [HelperName("Smoothing phase", Constants.En)]
    [HelperName("Фаза сглаживания", Constants.Ru)]
    [BlockDescription(nameof(CloseAboveLowAtr) + "." + nameof(smoothphase))]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(smoothphase), Constants.Ru)]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(smoothphase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "25", EditorMin = "-100", EditorMax = "100")]
    public int smoothphase { get; set; } = 0;

    [HelperName("Weighted ATR", Constants.En)]
    [HelperName("Взвешенный ATR", Constants.Ru)]
    [BlockDescription(nameof(CloseAboveLowAtr) + "." + nameof(WATR))]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(WATR), Constants.Ru)]
    [BlockHelperDescription(nameof(CloseAboveLowAtr) + "." + nameof(WATR), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool WATR { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, length = smooth, phase = smoothphase;
        bool weighted = WATR;
        if (period is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period));
        if (length is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(smooth));
        if (phase is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(smoothphase));

        var bars = source.Bars;
        var result = new double[bars.Count];
        Span<double> distances = stackalloc double[period];
        Span<double> ranges = stackalloc double[period];
        double previous = 0, atr = 0;
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double close = bar.Close, high = bar.High, low = bar.Low;
            double range = count == 0 ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
            // Do not carry the previous close or the smoother across a gap in input.
            if (!double.IsFinite(range) || !double.IsFinite(close) || high < low)
            {
                result[i] = double.NaN;
                count = 0;
                atr = 0;
                continue;
            }

            previous = close;
            int slot = count % period;
            distances[slot] = close - low;
            ranges[slot] = range;
            ++count;
            int n = Math.Min(period, count);
            if (weighted)
            {
                // TSLab LWMA starts at the first full window. In the ring the
                // oldest observation follows the newest and has weight one.
                if (n < period) continue;
                atr = Mean(ranges, (slot + 1) % period);
            }
            else
            {
                // Match TSLab ATR (old): include bar zero, average through
                // bar period + 1, then give each new true range weight 1 / period.
                int divisor = count <= period + 1 ? count : period;
                atr = atr > double.MaxValue / 128 || range > double.MaxValue / 128
                    ? atr + (range - atr) / divisor
                    : ((divisor - 1) * atr + range) / divisor;
            }

            // Only the denominator is weighted. A flat window contributes zero
            // to JMA. The different weights allow a genuine ratio above 100%.
            result[i] = atr > 0 ? 100 * (Mean(distances[..n]) / atr) : 0;
        }
        return length <= 1 ? result : new JMA { Length = length, Phase = phase }.Execute(result);
    }

    private static double Mean(ReadOnlySpan<double> window, int oldest = -1)
    {
        // Recompute the bounded window so a removed spike leaves no rounding
        // residue in a subsequent flat stretch. Keep large weighted sums finite.
        int n = window.Length;
        bool weighted = oldest >= 0;
        int divisor = weighted ? n * (n + 1) / 2 : n;
        double scale = 1;
        foreach (double x in window)
            if (x > double.MaxValue / 8192) { scale = 1.0 / 8192; break; }
        double sum = 0, error = 0;
        int k = weighted ? oldest : 0;
        for (int j = 1; j <= n; ++j)
        {
            double value = window[k] * scale * (weighted ? j : 1);
            double next = sum + value;
            error += sum >= value ? (sum - next) + value : (value - next) + sum;
            sum = next;
            if (++k == n) k = 0;
        }
        return (sum + error) / divisor / scale;
    }
}
