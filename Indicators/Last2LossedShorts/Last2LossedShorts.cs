using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two Consecutive Losing Short Positions", "Две убыточные короткие позиции подряд")]
[HelperName("Two Consecutive Losing Short Positions", Language = Constants.En)]
[HelperName("Две убыточные короткие позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last2LossedShorts))]
[BlockHelperDescription(nameof(Last2LossedShorts), Constants.Ru)]
[BlockHelperDescription(nameof(Last2LossedShorts), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last2LossedShorts : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (previous, latest) = LastTwoClosedPositions.Find(source, barNum);
        return previous is { IsShort: true } && latest is { IsShort: true }
            && previous.Profit() < 0 && latest.Profit() < 0;
    }
}
