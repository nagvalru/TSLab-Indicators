using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Last Trade Price Relative to the Previous Day’s Valuation", "Цена последней сделки относительно оценки предыдущего дня по текущему снимку FinInfo")]
[HelperName("Current Last Trade Price Relative to the Previous Day’s Valuation", Language = Constants.En)]
[HelperName("Цена последней сделки относительно оценки предыдущего дня по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtPrice2PrevAvg))]
[BlockHelperDescription(nameof(FinInfoRtPrice2PrevAvg), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtPrice2PrevAvg), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtPrice2PrevAvg : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Use the reported value as is. The provider defines its units.
        if (source.FinInfo?.Price2PrevAvg is double relativePrice)
            Array.Fill(values, relativePrice);

        return values;
    }
}
