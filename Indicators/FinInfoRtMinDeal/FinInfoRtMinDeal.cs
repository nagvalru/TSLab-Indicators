using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Lowest Trade Price", "Минимальная цена сделки по текущему снимку FinInfo")]
[HelperName("Current Lowest Trade Price", Language = Constants.En)]
[HelperName("Минимальная цена сделки по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtMinDeal))]
[BlockHelperDescription(nameof(FinInfoRtMinDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtMinDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtMinDeal : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the session low from one snapshot, independently of the bar lows.
        if (source.FinInfo?.MinDeal is double price)
            Array.Fill(values, price);

        return values;
    }
}
