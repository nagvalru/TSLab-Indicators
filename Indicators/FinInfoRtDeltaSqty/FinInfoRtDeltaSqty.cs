using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Order Volume Delta", "Дельта объёма заявок по текущему снимку FinInfo")]
[HelperName("Current Order Volume Delta", Language = Constants.En)]
[HelperName("Дельта объёма заявок по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtDeltaSqty))]
[BlockHelperDescription(nameof(FinInfoRtDeltaSqty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtDeltaSqty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtDeltaSqty : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // A single snapshot supplies both volumes for the entire series.
        var snapshot = source.FinInfo;
        double delta = (snapshot?.BuySqty ?? 0) - (snapshot?.SellSqty ?? 0);
        Array.Fill(values, delta);
        return values;
    }
}
