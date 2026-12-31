using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two Consecutive Profitable Long Positions", "Две прибыльные длинные позиции подряд")]
[HelperName("Two Consecutive Profitable Long Positions", Language = Constants.En)]
[HelperName("Две прибыльные длинные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last2ProfitLongs))]
[BlockHelperDescription(nameof(Last2ProfitLongs), Constants.Ru)]
[BlockHelperDescription(nameof(Last2ProfitLongs), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last2ProfitLongs : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (previous, latest) = LastTwoClosedPositions.Find(source, barNum);
        return previous is { IsLong: true } && latest is { IsLong: true }
            && previous.Profit() > 0 && latest.Profit() > 0;
    }
}
