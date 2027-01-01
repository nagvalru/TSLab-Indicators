using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Last Trade Price for the Previous Trading Day", "Цена последней сделки предыдущего дня по текущему снимку FinInfo")]
[HelperName("Last Trade Price for the Previous Trading Day", Language = Constants.En)]
[HelperName("Цена последней сделки предыдущего дня по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtPrevPrice))]
[BlockHelperDescription(nameof(FinInfoRtPrevPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtPrevPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtPrevPrice : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the previous trading day's last trade price from one snapshot, independently of the individual bar closes.
        if (source.FinInfo?.PrevPrice is double price)
            Array.Fill(values, price);

        return values;
    }
}
