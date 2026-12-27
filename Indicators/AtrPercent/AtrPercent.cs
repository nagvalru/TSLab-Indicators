using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ATR as a Percentage of the Bar Midpoint", "ATR в процентах от середины диапазона")]
[HelperName("ATR as a Percentage of the Bar Midpoint", Language = Constants.En)]
[HelperName("ATR в процентах от середины диапазона", Language = Constants.Ru)]
[BlockDescription(nameof(AtrPercent))]
[BlockHelperDescription(nameof(AtrPercent), Constants.Ru)]
[BlockHelperDescription(nameof(AtrPercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AtrPercent : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AtrPercent) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100")]
    public int Period { get; set; } = 10;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(AtrPercent) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20")]
    public int Smooth { get; set; } = 0;

    [HelperName("Weighted ATR", Constants.En)]
    [HelperName("Взвешенный ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrPercent) + "." + nameof(WATR))]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(WATR), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrPercent) + "." + nameof(WATR), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool WATR { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, length = Smooth;
        bool weighted = WATR;
        if (period is < 5 or > 100) throw new ArgumentOutOfRangeException(nameof(Period));
        if (length is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(Smooth));

        var bars = source.Bars;
        var result = new double[bars.Count];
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
            ranges[slot] = range;
            ++count;
            if (weighted)
            {
                // TSLab LWMA starts at the first full window. In the ring the
                // oldest observation follows the newest and has weight one.
                if (count < period) continue;
                atr = WeightedMean(ranges, (slot + 1) % period);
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

            result[i] = atr;
        }

        // Smooth the range in price units. A zero midpoint makes only that
        // percentage undefined and must not interrupt the ATR or JMA history.
        IList<double> output = length == 0 ? result : new JMA { Length = length, Phase = 0 }.Execute(result);
        for (int i = 0; i < output.Count; ++i)
        {
            var bar = bars[i];
            double midpoint = (bar.High + bar.Low) * 0.5;
            if (double.IsInfinity(midpoint)) midpoint = bar.High * 0.5 + bar.Low * 0.5;
            output[i] = midpoint == 0 ? double.NaN : 100 * (output[i] / midpoint);
        }
        return output;
    }

    private static double WeightedMean(ReadOnlySpan<double> window, int oldest)
    {
        // Recompute the bounded window so a removed spike leaves no rounding
        // residue in a subsequent flat stretch. Keep large weighted sums finite.
        int n = window.Length;
        int divisor = n * (n + 1) / 2;
        double scale = 1;
        foreach (double x in window)
            if (x > double.MaxValue / 8192) { scale = 1.0 / 8192; break; }
        double sum = 0, error = 0;
        int k = oldest;
        for (int j = 1; j <= n; ++j)
        {
            double value = window[k] * scale * j;
            double next = sum + value;
            error += sum >= value ? (sum - next) + value : (value - next) + sum;
            sum = next;
            if (++k == n) k = 0;
        }
        return (sum + error) / divisor / scale;
    }
}
