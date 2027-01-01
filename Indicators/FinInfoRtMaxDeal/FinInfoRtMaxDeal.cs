using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Highest Trade Price", "Максимальная цена сделки по текущему снимку FinInfo")]
[HelperName("Current Highest Trade Price", Language = Constants.En)]
[HelperName("Максимальная цена сделки по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtMaxDeal))]
[BlockHelperDescription(nameof(FinInfoRtMaxDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtMaxDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtMaxDeal : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the session high from one snapshot, independently of the bar highs.
        if (source.FinInfo?.MaxDeal is double price)
            Array.Fill(values, price);

        return values;
    }
}
