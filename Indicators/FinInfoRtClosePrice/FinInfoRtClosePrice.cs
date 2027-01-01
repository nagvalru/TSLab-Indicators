using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Closing Price", "Цена закрытия по текущему снимку FinInfo")]
[HelperName("Current Closing Price", Language = Constants.En)]
[HelperName("Цена закрытия по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtClosePrice))]
[BlockHelperDescription(nameof(FinInfoRtClosePrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtClosePrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtClosePrice : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // ClosePrice is the previous session close from the feed, shared by all bars.
        if (source.FinInfo?.ClosePrice is double price)
            Array.Fill(values, price);

        return values;
    }
}
