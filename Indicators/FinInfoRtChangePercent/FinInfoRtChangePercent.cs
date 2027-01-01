using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Percentage Price Change", "Изменение цены в процентах по текущему снимку FinInfo")]
[HelperName("Current Percentage Price Change", Language = Constants.En)]
[HelperName("Изменение цены в процентах по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtChangePercent))]
[BlockHelperDescription(nameof(FinInfoRtChangePercent), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtChangePercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtChangePercent : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // ChangePercent already contains the signed percentage reported by the provider.
        if (source.FinInfo?.ChangePercent is double percent)
            Array.Fill(values, percent);

        return values;
    }
}
