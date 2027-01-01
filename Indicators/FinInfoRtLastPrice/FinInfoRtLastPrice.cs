using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Last Trade Price", "Цена последней сделки по текущему снимку FinInfo")]
[HelperName("Current Last Trade Price", Language = Constants.En)]
[HelperName("Цена последней сделки по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtLastPrice))]
[BlockHelperDescription(nameof(FinInfoRtLastPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtLastPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtLastPrice : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the current last trade once, independently of individual bar closes.
        if (source.FinInfo?.LastPrice is double price)
            Array.Fill(values, price);

        return values;
    }
}
