using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Price Change", "Изменение цены по текущему снимку FinInfo")]
[HelperName("Current Price Change", Language = Constants.En)]
[HelperName("Изменение цены по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtChange))]
[BlockHelperDescription(nameof(FinInfoRtChange), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtChange), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtChange : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // The data feed supplies the signed price change for the entire snapshot.
        if (source.FinInfo?.Change is double change)
            Array.Fill(values, change);

        return values;
    }
}
