using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ichimoku Cloud when A < B", "Облако Ишимоку при А < Б")]
[HelperName("Ichimoku Cloud when A < B", Language = Constants.En)]
[HelperName("Облако Ишимоку при А < Б", Language = Constants.Ru)]
[BlockDescription(nameof(CloudDn))]
[BlockHelperDescription(nameof(CloudDn), Constants.Ru)]
[BlockHelperDescription(nameof(CloudDn), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "senkouA")]
[Input(1, TemplateTypes.DOUBLE, false, "senkouB")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CloudDn : IStreamHandler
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
        for (int i = 0; i < count; ++i)
        {
            double a = senkouA[i], b = senkouB[i];
            // Bar 1 (index 0) uses B. Parity is relative to the beginning
            // of the entire input, even when A is at or above B on earlier bars.
            // Failed comparisons, including NaN, leave the original zero.
            if (a < b)
                result[i] = i % 2 == 0 ? b : a;
        }
        return result;
    }
}
