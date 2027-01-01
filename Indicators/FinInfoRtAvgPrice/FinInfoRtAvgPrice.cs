using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Average Price", "Средняя цена по текущему снимку FinInfo")]
[HelperName("Current Average Price", Language = Constants.En)]
[HelperName("Средняя цена по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtAvgPrice))]
[BlockHelperDescription(nameof(FinInfoRtAvgPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtAvgPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtAvgPrice : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // AvgPrice is the session average supplied by the feed, shared by all bars.
        if (source.FinInfo?.AvgPrice is double price)
            Array.Fill(values, price);

        return values;
    }
}
