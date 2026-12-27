using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Step EMA", "Ступенчатая EMA")]
[HelperName("Step EMA", Language = Constants.En)]
[HelperName("Ступенчатая EMA", Language = Constants.Ru)]
[BlockDescription(nameof(StepEma))]
[BlockHelperDescription(nameof(StepEma), Constants.Ru)]
[BlockHelperDescription(nameof(StepEma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StepEma : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(StepEma) + "." + nameof(EMAperiod))]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(EMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(EMAperiod), Constants.En)]
    [HandlerParameter(true, "30", Min = "1", Max = "60", Step = "1", Name = "EMAperiod", NotOptimized = false)]
    public int EMAperiod { get; set; } = 30;

    [HelperName("Range smoothing period", Constants.En)]
    [HelperName("Период сглаживания диапазона", Constants.Ru)]
    [BlockDescription(nameof(StepEma) + "." + nameof(ERangePeriod))]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(ERangePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(ERangePeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "30", Step = "1", Name = "ERangePeriod", NotOptimized = false)]
    public int ERangePeriod { get; set; } = 14;

    [HelperName("Range window", Constants.En)]
    [HelperName("Период расчёта диапазона", Constants.Ru)]
    [BlockDescription(nameof(StepEma) + "." + nameof(ERangeWindow))]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(ERangeWindow), Constants.Ru)]
    [BlockHelperDescription(nameof(StepEma) + "." + nameof(ERangeWindow), Constants.En)]
    [HandlerParameter(true, "8", Min = "1", Max = "20", Step = "1", Name = "ERangeWindow", NotOptimized = false)]
    public int ERangeWindow { get; set; } = 8;

    // The single numeric input is also the source of the range. The TSLab
    // version includes the current value in its highest/lowest window.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Count;
        if (count == 0) return Array.Empty<double>();
        int period = Math.Max(1, EMAperiod);
        int rangePeriod = Math.Max(1, ERangePeriod);
        // Keep the original fallback for an oversized window. A zero-length
        // range used to throw when the smoothing period was one.
        int width = ERangeWindow > rangePeriod ? Math.Max(1, rangePeriod / 2) : Math.Max(1, ERangeWindow);
        double alpha = 2.0 / (period + 1.0), beta = 2.0 / (rangePeriod + 1.0);
        var result = new double[count];
        int start = 0;
        double previous = 0, halfRange = 0;
        for (int i = 0; i < count; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Start each continuous run at its first value. Zero is a valid
            // price and a valid EMA, never a marker for a missing direction.
            if (i == start || period == 1 || width == 1)
            {
                result[i] = previous = price;
                halfRange = 0;
                continue;
            }

            // Width is at most 20 in the editor. Scan only those samples,
            // without allocating rolling extrema or separate up/down lines.
            double low = price, high = price;
            for (int j = Math.Max(start, i - width + 1); j < i; ++j)
            {
                double sample = source[j];
                if (sample < low) low = sample;
                if (sample > high) high = sample;
            }
            // Store half the smoothed range to handle finite values of opposite
            // signs whose difference would overflow. The limit is a FULL range.
            double span = high - low;
            double half = double.IsFinite(span) ? span * 0.5 : high * 0.5 - low * 0.5;
            halfRange += beta * (half - halfRange);
            double delta = price - previous;
            double candidate = double.IsFinite(delta)
                ? previous + alpha * delta
                : (1 - alpha) * previous + alpha * price;
            double limit = 2 * halfRange;
            if (double.IsFinite(limit))
                previous = Math.Clamp(candidate, price - limit, price + limit);
            else
                previous = 2 * Math.Clamp(candidate * 0.5, price * 0.5 - halfRange, price * 0.5 + halfRange);
            result[i] = previous;
        }
        return result;
    }
}
