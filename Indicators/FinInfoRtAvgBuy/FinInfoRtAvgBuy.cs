using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Average Buy Order Size", "Средний объём заявки на покупку по текущему снимку FinInfo")]
[HelperName("Current Average Buy Order Size", Language = Constants.En)]
[HelperName("Средний объём заявки на покупку по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtAvgBuy))]
[BlockHelperDescription(nameof(FinInfoRtAvgBuy), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtAvgBuy), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtAvgBuy : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // A recalculation uses one current snapshot for the entire series.
        var snapshot = source.FinInfo;
        double count = snapshot?.BuyCount ?? 0;
        if (count != 0)
            Array.Fill(values, (snapshot?.BuySqty ?? 0) / count);

        return values;
    }
}
