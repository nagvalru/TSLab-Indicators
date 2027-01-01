using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Session Open Price", "Цена открытия по текущему снимку FinInfo")]
[HelperName("Current Session Open Price", Language = Constants.En)]
[HelperName("Цена открытия по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtOpenPrice))]
[BlockHelperDescription(nameof(FinInfoRtOpenPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtOpenPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtOpenPrice : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // Read the session open from one snapshot, independently of the individual bar opens.
        if (source.FinInfo?.OpenPrice is double price)
            Array.Fill(values, price);

        return values;
    }
}
