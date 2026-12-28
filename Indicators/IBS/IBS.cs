using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Internal Bar Strength (IBS)", "Положение закрытия в свече (IBS)")]
[HelperName("Internal Bar Strength (IBS)", Language = Constants.En)]
[HelperName("Положение закрытия в свече (IBS)", Language = Constants.Ru)]
[BlockDescription(nameof(IBS))]
[BlockHelperDescription(nameof(IBS), Constants.Ru)]
[BlockHelperDescription(nameof(IBS), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class IBS : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(IBS) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(IBS) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(IBS) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "10", Step = "1", EditorMin = "1")]
    public int Length { get; set; } = 5;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Length;
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(Length));
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();

        var result = new double[bars.Count];
        int count = 0;
        double sum = 0, correction = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double value = Position(bars[i]);
            if (double.IsNaN(value))
            {
                result[i] = double.NaN;
                sum = correction = 0;
                count = 0;
                continue;
            }

            // Each bar has equal weight, even when its range is very narrow.
            if (count == period)
                Add(-Position(bars[i - period]));
            else
                ++count;
            Add(value);
            result[i] = Math.Clamp(100 * ((sum + correction) / count), 0, 100);
        }
        return result;

        // Preserve small contributions when older bars leave a long rolling sum.
        void Add(double x)
        {
            double next = sum + x;
            correction += Math.Abs(sum) >= Math.Abs(x) ? (sum - next) + x : (x - next) + sum;
            sum = next;
        }
    }

    private static double Position(TSLab.DataSource.IDataBar? bar)
    {
        if (bar == null) return double.NaN;
        double high = bar.High, low = bar.Low, close = bar.Close;
        if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
            || close < low || close > high)
            return double.NaN;

        // A bar with a single price has no preferred end of its range.
        if (high == low) return 0.5;
        double range = high - low;
        return double.IsFinite(range)
            ? (close - low) / range
            : (close * 0.5 - low * 0.5) / (high * 0.5 - low * 0.5);
    }
}
