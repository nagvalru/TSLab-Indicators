using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Body ATR", "ATR по телам свечей")]
[HelperName("Body ATR", Language = Constants.En)]
[HelperName("ATR по телам свечей", Language = Constants.Ru)]
[BlockDescription(nameof(BodyATR))]
[BlockHelperDescription(nameof(BodyATR), Constants.Ru)]
[BlockHelperDescription(nameof(BodyATR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BodyATR : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(BodyATR) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(BodyATR) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(BodyATR) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100")]
    public int Period { get; set; } = 10;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(BodyATR) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(BodyATR) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(BodyATR) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20")]
    public int Smooth { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period is < 5 or > 100)
            throw new ArgumentOutOfRangeException(nameof(Period));
        if (Smooth is < 0 or > 20)
            throw new ArgumentOutOfRangeException(nameof(Smooth));

        var bars = source.Bars;
        var result = new double[bars.Count];
        Span<double> window = stackalloc double[period];
        int count = 0;
        double previous = 0, prefix = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double open = bar.Open, close = bar.Close;
            if (!double.IsFinite(open) || !double.IsFinite(close))
            {
                result[i] = double.NaN;
                count = 0;
                prefix = 0;
                continue;
            }

            // The first bar of a continuous run has no previous close.
            if (count == 0) previous = open;
            double range = Math.Max(previous, Math.Max(open, close))
                         - Math.Min(previous, Math.Min(open, close));
            previous = close;

            // Add a suffix of the previous group to the current prefix.
            // No subtraction of expired ranges or drift over a long history.
            int slot = count % period;
            if (slot == 0 && count != 0)
            {
                for (int j = period - 2; j >= 0; --j)
                    window[j] += window[j + 1];
                prefix = 0;
            }
            window[slot] = range;
            prefix += range;
            double suffix = count >= period && slot + 1 < period ? window[slot + 1] : 0;
            result[i] = (prefix + suffix) / Math.Min(++count, period);
        }
        return Smooth == 0 ? result : new JMA { Length = Smooth, Phase = 0 }.Execute(result);
    }
}
