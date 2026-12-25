using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Kaufman volatility (vvTSLtools)", "Волатильность по Кауфману (vvTSLtools)")]
[HelperName("Kaufman volatility (vvTSLtools)", Language = Constants.En)]
[HelperName("Волатильность по Кауфману (vvTSLtools)", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanVolatility))]
[BlockHelperDescription(nameof(KaufmanVolatility), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanVolatility), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanVolatility : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanVolatility) + "." + nameof(ERperiod))]
    [BlockHelperDescription(nameof(KaufmanVolatility) + "." + nameof(ERperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanVolatility) + "." + nameof(ERperiod), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "50", Step = "1")]
    public int ERperiod { get; set; } = 10;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(KaufmanVolatility) + "." + nameof(smooth))]
    [BlockHelperDescription(nameof(KaufmanVolatility) + "." + nameof(smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanVolatility) + "." + nameof(smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1")]
    public int smooth { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int period = ERperiod > 0 ? ERperiod : 10;
        var result = new double[source.Count];

        // vvTSLtools leaves an extra initial zero. Bar period + 1 (zero based)
        // is the first reported window, spanning samples 1 through period + 1.
        // Check the available length before adding one to avoid integer overflow.
        if (period >= result.Length - 1) return result;
        for (int end = period + 1; end < result.Length; ++end)
        {
            // Sum newest to oldest as in KaufmanVolty. Recomputing each short
            // window avoids cancellation as large moves or gaps drop out.
            double current = source[end], distance = 0;
            for (int i = end - 1; i >= end - period; --i)
            {
                double previous = source[i];
                distance += Math.Abs(current - previous);
                current = previous;
            }
            result[end] = double.IsFinite(distance) ? distance : double.NaN;
        }

        // Use the same fixed-phase post-filter as KaufmanEfficiencyRatio.
        if (smooth > 0) EfficiencySmoothing.Apply(result, smooth);
        return result;
    }
}
