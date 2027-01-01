using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Trading Status", "Статус торгов по текущему снимку FinInfo")]
[HelperName("Current Trading Status", Language = Constants.En)]
[HelperName("Статус торгов по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtReaderIsTradingEnabled))]
[BlockHelperDescription(nameof(FinInfoRtReaderIsTradingEnabled), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtReaderIsTradingEnabled), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class FinInfoRtReaderIsTradingEnabled : IBar2BoolsHandler
{
    public IList<bool> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new bool[source.Bars.Count];
        if (values.Length > 0 && source.FinInfo?.IsTradingEnabled == true)
            Array.Fill(values, true);

        return values;
    }
}
