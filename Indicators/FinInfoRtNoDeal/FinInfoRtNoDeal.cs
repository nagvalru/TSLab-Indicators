using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Daily Trade Count", "Число сделок по текущему снимку FinInfo")]
[HelperName("Current Daily Trade Count", Language = Constants.En)]
[HelperName("Число сделок по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtNoDeal))]
[BlockHelperDescription(nameof(FinInfoRtNoDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtNoDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtNoDeal : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the trading day total once. Bar trades and volume are independent of this field.
        if (source.FinInfo?.NoDeal is double count)
            Array.Fill(values, count);

        return values;
    }
}
