using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Average Sell Order Size", "Средний объём заявки на продажу по текущему снимку FinInfo")]
[HelperName("Current Average Sell Order Size", Language = Constants.En)]
[HelperName("Средний объём заявки на продажу по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtAvgSell))]
[BlockHelperDescription(nameof(FinInfoRtAvgSell), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtAvgSell), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtAvgSell : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // A recalculation uses one current snapshot for the entire series.
        var snapshot = source.FinInfo;
        double count = snapshot?.SellCount ?? 0;
        if (count != 0)
            Array.Fill(values, (snapshot?.SellSqty ?? 0) / count);

        return values;
    }
}
