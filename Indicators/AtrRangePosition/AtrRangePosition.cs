using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Min-Max Normalized ATR", "Нормированный ATR")]
[HelperName("Min-Max Normalized ATR", Language = Constants.En)]
[HelperName("Нормированный ATR", Language = Constants.Ru)]
[BlockDescription(nameof(AtrRangePosition))]
[BlockHelperDescription(nameof(AtrRangePosition), Constants.Ru)]
[BlockHelperDescription(nameof(AtrRangePosition), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AtrRangePosition : IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrRangePosition) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(AtrRangePosition) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrRangePosition) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int AtrPeriod { get; set; } = 5;

    [HelperName("Normalization period", Constants.En)]
    [HelperName("Период нормировки", Constants.Ru)]
    [BlockDescription(nameof(AtrRangePosition) + "." + nameof(NormPeriod))]
    [BlockHelperDescription(nameof(AtrRangePosition) + "." + nameof(NormPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrRangePosition) + "." + nameof(NormPeriod), Constants.En)]
    [HandlerParameter(true, "100", Min = "0", Max = "100", Step = "5", EditorMin = "0", EditorMax = "100")]
    public int NormPeriod { get; set; } = 100;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = AtrPeriod, window = NormPeriod;
        if (period is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(AtrPeriod));
        if (window is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(NormPeriod));

        var bars = source.Bars;
        var result = new double[bars.Count];
        // Zero lookback has no extrema. Retain the original zero output.
        if (window == 0) return result;

        Span<double> ranges = stackalloc double[period];
        Span<Average> recent = stackalloc Average[window];
        double previous = 0;
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            // No previous close on the first bar, or immediately after a gap.
            double range = count == 0 ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
            if (!double.IsFinite(range) || !double.IsFinite(close) || high < low)
            {
                result[i] = double.NaN;
                count = 0;
                continue;
            }

            previous = close;
            ranges[count % period] = range;
            // Like the built-in SMA, use available observations during warmup.
            var atr = Mean(ranges[..Math.Min(count + 1, period)]);
            recent[count % window] = atr;
            count++;
            var min = atr;
            var max = atr;
            foreach (var value in recent[..Math.Min(count, window)])
            {
                if (value.LessThan(min)) min = value;
                if (max.LessThan(value)) max = value;
            }

            // Scale the position within the ATR range, not ATR / close.
            // Equal bounds carry no relative position. Use zero by convention.
            double width = max.Minus(min);
            result[i] = width > 0 ? 100 * (atr.Minus(min) / width) : 0;
        }
        return result;
    }

    // Retain the low part as two distinct means may round to the same double.
    // This matters when normalizing small changes on a large constant base.
    private readonly record struct Average(double Value, double Residual)
    {
        public bool LessThan(Average other) =>
            Value < other.Value || (Value == other.Value && Residual < other.Residual);

        public double Minus(Average other) => (Value - other.Value) + (Residual - other.Residual);
    }

    private static Average Mean(ReadOnlySpan<double> ranges)
    {
        // Recompute the short window with compensated summation. A departing
        // outlier cannot leave a rounding error in subsequent windows.
        double scale = 1;
        foreach (double x in ranges)
            if (x > double.MaxValue / 128) { scale = 1.0 / 128; break; }
        double sum = 0, error = 0;
        foreach (double range in ranges)
        {
            double x = range * scale;
            double next = sum + x;
            error += sum >= x ? (sum - next) + x : (x - next) + sum;
            sum = next;
        }
        double mean = sum / ranges.Length;
        double correction = (Math.FusedMultiplyAdd(-mean, ranges.Length, sum) + error) / ranges.Length;
        double rounded = mean + correction;
        return new Average(rounded / scale, ((mean - rounded) + correction) / scale);
    }
}
