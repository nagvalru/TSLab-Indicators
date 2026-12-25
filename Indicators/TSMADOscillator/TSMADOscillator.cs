using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

// Keep the original global type, input names and integer Combine for saved scripts.
[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("TSMAD oscillator", "Осциллятор TSMAD")]
[HelperName("TSMAD oscillator", Language = Constants.En)]
[HelperName("Осциллятор TSMAD", Language = Constants.Ru)]
[BlockDescription(nameof(TSMADOscillator))]
[BlockHelperDescription(nameof(TSMADOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(TSMADOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(4)]
[Input(0, TemplateTypes.DOUBLE, false, "Open")]
[Input(1, TemplateTypes.DOUBLE, false, "High")]
[Input(2, TemplateTypes.DOUBLE, false, "Low")]
[Input(3, TemplateTypes.DOUBLE, false, "Close")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TSMADOscillator : IStreamHandler
{
    [HelperName("Include previous close", Constants.En)]
    [HelperName("Учёт предыдущего закрытия", Constants.Ru)]
    [BlockDescription(nameof(TSMADOscillator) + "." + nameof(Combine))]
    [BlockHelperDescription(nameof(TSMADOscillator) + "." + nameof(Combine), Constants.Ru)]
    [BlockHelperDescription(nameof(TSMADOscillator) + "." + nameof(Combine), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "1", Step = "1")]
    public int Combine { get; set; } = 1;

    public IList<double> Execute(IList<double> open, IList<double> high, IList<double> low, IList<double> close)
    {
        if (open == null || high == null || low == null || close == null)
            return Array.Empty<double>();
        int count = Math.Min(Math.Min(open.Count, high.Count), Math.Min(low.Count, close.Count));
        if (count == 0) return Array.Empty<double>();

        var result = new double[count];
        bool combine = Combine != 0;
        for (int i = 0; i < count; ++i)
        {
            double o = open[i], h = high[i], l = low[i], c = close[i];
            if (!double.IsFinite(o) || !double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                result[i] = double.NaN;
                continue;
            }

            // Only the range can expand. The candle body always starts at the current
            // open. On the first bar or after a missing close use the bar alone.
            if (combine && i > 0 && double.IsFinite(close[i - 1]))
            {
                double previous = close[i - 1];
                if (previous > h) h = previous;
                if (previous < l) l = previous;
            }
            double width = h - l;
            if (width <= 0)
            {
                result[i] = 0.5;
                continue;
            }
            // (H - O + C - L) / (2 * width) = 0.5 + (C - O) / (2 * width).
            // Preserve the original operation order on ordinary prices. Rescale
            // extreme finite inputs before doubling the width could overflow.
            if (width > double.MaxValue / 2)
            {
                h *= 0.25; l *= 0.25; o *= 0.25; c *= 0.25;
                width = h - l;
            }
            result[i] = ((h - o) + (c - l)) / (2 * width);
        }
        return result;
    }
}
