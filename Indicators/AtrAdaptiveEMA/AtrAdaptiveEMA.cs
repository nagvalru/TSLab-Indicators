using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ATR-Adaptive EMA", "EMA с адаптацией по ATR")]
[HelperName("ATR-Adaptive EMA", Language = Constants.En)]
[HelperName("EMA с адаптацией по ATR", Language = Constants.Ru)]
[BlockDescription(nameof(AtrAdaptiveEMA))]
[BlockHelperDescription(nameof(AtrAdaptiveEMA), Constants.Ru)]
[BlockHelperDescription(nameof(AtrAdaptiveEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AtrAdaptiveEMA : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("First ATR period", Constants.En)]
    [HelperName("Первый период ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod1))]
    [BlockHelperDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod1), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod1), Constants.En)]
    [HandlerParameter(true, "50", Min = "1", Max = "60", Step = "1", Name = "AtrPeriod1", NotOptimized = false)]
    public int AtrPeriod1 { get; set; } = 50;

    [HelperName("Second ATR period", Constants.En)]
    [HelperName("Второй период ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod2))]
    [BlockHelperDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod2), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrAdaptiveEMA) + "." + nameof(AtrPeriod2), Constants.En)]
    [HandlerParameter(true, "150", Min = "1", Max = "200", Step = "1", Name = "AtrPeriod2", NotOptimized = false)]
    public int AtrPeriod2 { get; set; } = 150;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var result = new double[bars.Count];
        int p = Math.Clamp(AtrPeriod1, 1, 60);
        int q = Math.Clamp(AtrPeriod2, 1, 200);
        double factor = 2.0 / (p + 1);
        double first = 0, second = 0, lastClose = 0, level = 0;
        int age = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            double close = bar.Close, high = bar.High, low = bar.Low;
            if (!double.IsFinite(close) || !double.IsFinite(high) || !double.IsFinite(low))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            // Start each continuous run at the close. Both ATRs count a zero
            // range on the first bar, even when the candle itself has a range.
            if (age == 0)
            {
                first = second = 0;
                level = close;
            }
            else
            {
                double tr = Math.Max(Math.Abs(high - low),
                    Math.Max(Math.Abs(high - lastClose), Math.Abs(low - lastClose)));
                first = Update(first, tr, age, p);
                second = Update(second, tr, age, q);
                if (age <= q)
                    level = close;
                else if (second > 0)
                {
                    // Preserve weights above one: the line can overshoot.
                    // A zero denominator gives no usable ratio. Hold the level
                    // so the next nonzero range can resume the calculation.
                    double weight = factor * (first / second);
                    level += weight * (close - level);
                }
            }

            if (!double.IsFinite(level) || !double.IsFinite(first) || !double.IsFinite(second))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }
            result[i] = level;
            lastClose = close;
            age++;
        }
        return result;
    }

    // At index period the expanding mean still includes the initial zero.
    // From the next bar on, Wilder smoothing assigns 1 / period to the new range.
    private static double Update(double previous, double range, int index, int period) =>
        index <= period ? (previous * index + range) / (index + 1)
                        : (previous * (period - 1) + range) / period;
}
