using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Trade Volume", "Объём сделок по текущему снимку FinInfo")]
[HelperName("Current Trade Volume", Language = Constants.En)]
[HelperName("Объём сделок по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtSumQty))]
[BlockHelperDescription(nameof(FinInfoRtSumQty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtSumQty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtSumQty : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // SumQty is the current snapshot value. Do not accumulate the volumes of historical bars.
        if (source.FinInfo?.SumQty is double quantity)
            Array.Fill(values, quantity);

        return values;
    }
}
