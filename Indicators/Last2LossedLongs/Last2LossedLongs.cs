using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two Consecutive Losing Long Positions", "Две убыточные длинные позиции подряд")]
[HelperName("Two Consecutive Losing Long Positions", Language = Constants.En)]
[HelperName("Две убыточные длинные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last2LossedLongs))]
[BlockHelperDescription(nameof(Last2LossedLongs), Constants.Ru)]
[BlockHelperDescription(nameof(Last2LossedLongs), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last2LossedLongs : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (previous, latest) = LastTwoClosedPositions.Find(source, barNum);
        return previous is { IsLong: true } && latest is { IsLong: true }
            && previous.Profit() < 0 && latest.Profit() < 0;
    }
}
