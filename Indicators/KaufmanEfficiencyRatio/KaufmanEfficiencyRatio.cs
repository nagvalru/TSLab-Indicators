using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Kaufman efficiency ratio (vvTSLtools)", "Коэффициент эффективности Кауфмана (vvTSLtools)")]
[HelperName("Kaufman efficiency ratio (vvTSLtools)", Language = Constants.En)]
[HelperName("Коэффициент эффективности Кауфмана (vvTSLtools)", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanEfficiencyRatio))]
[BlockHelperDescription(nameof(KaufmanEfficiencyRatio), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanEfficiencyRatio), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanEfficiencyRatio : IStreamHandler
{
    [HelperName("ER period", Constants.En)]
    [HelperName("Период ER", Constants.Ru)]
    [BlockDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(ERperiod))]
    [BlockHelperDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(ERperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(ERperiod), Constants.En)]
    [HandlerParameter(true, "10", Min = "6", Max = "60", Step = "1")]
    public int ERperiod { get; set; } = 10;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanEfficiencyRatio) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1")]
    public int postSmooth { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int period = ERperiod > 0 ? ERperiod : 10;
        var result = new double[source.Count];

        // The first complete window needs period + 1 samples. Preserve the order
        // of addition to keep exact reversals and very small moves reproducible.
        for (int end = period; end < result.Length; end++)
        {
            double previous = source[end], distance = 0;
            for (int i = end - 1; i >= end - period; --i)
            {
                double next = source[i];
                distance += Math.Abs(previous - next);
                previous = next;
            }
            double movement = Math.Abs(source[end] - previous);
            // vvTSLtools substitutes both zeros independently, including 0/0.
            result[end] = !double.IsFinite(distance) ? double.NaN
                : (movement == 0 ? 1e-9 : movement) / (distance == 0 ? 1e-9 : distance);
        }

        if (postSmooth > 0)
            EfficiencySmoothing.Apply(result, postSmooth);
        return result;
    }
}
