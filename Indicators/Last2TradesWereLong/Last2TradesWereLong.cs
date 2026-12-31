using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two Consecutive Long Positions", "Две длинные позиции подряд")]
[HelperName("Two Consecutive Long Positions", Language = Constants.En)]
[HelperName("Две длинные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last2TradesWereLong))]
[BlockHelperDescription(nameof(Last2TradesWereLong), Constants.Ru)]
[BlockHelperDescription(nameof(Last2TradesWereLong), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last2TradesWereLong : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (previous, latest) = LastTwoClosedPositions.Find(source, barNum);
        return previous is { IsLong: true } && latest is { IsLong: true };
    }
}
