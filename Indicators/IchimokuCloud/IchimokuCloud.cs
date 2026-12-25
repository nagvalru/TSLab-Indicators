using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Alternating Ichimoku Cloud Edges", "Чередование границ облака Ишимоку")]
[HelperName("Alternating Ichimoku Cloud Edges", Language = Constants.En)]
[HelperName("Чередование границ облака Ишимоку", Language = Constants.Ru)]
[BlockDescription(nameof(IchimokuCloud))]
[BlockHelperDescription(nameof(IchimokuCloud), Constants.Ru)]
[BlockHelperDescription(nameof(IchimokuCloud), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "senkouA")]
[Input(1, TemplateTypes.DOUBLE, false, "senkouB")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class IchimokuCloud : IStreamHandler
{
    public IList<double>? Execute(IList<double> senkouA, IList<double> senkouB)
    {
        ArgumentNullException.ThrowIfNull(senkouA);
        ArgumentNullException.ThrowIfNull(senkouB);
        int count = senkouA.Count;
        // A pair is required for every bar. Preserve the original no-series
        // result for mismatched inputs instead of aligning unrelated bars.
        if (count != senkouB.Count)
            return null;

        var result = new double[count];
        // Bar 1 has index 0. Initial zeros also count towards parity.
        for (int i = 0; i < count; ++i)
            result[i] = i % 2 == 0 ? senkouB[i] : senkouA[i];

        return result;
    }
}
