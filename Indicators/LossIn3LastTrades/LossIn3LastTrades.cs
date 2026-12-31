using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Three Consecutive Losing Positions", "Три убыточные позиции подряд")]
[HelperName("Three Consecutive Losing Positions", Language = Constants.En)]
[HelperName("Три убыточные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(LossIn3LastTrades))]
[BlockHelperDescription(nameof(LossIn3LastTrades), Constants.Ru)]
[BlockHelperDescription(nameof(LossIn3LastTrades), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class LossIn3LastTrades : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        // All three positions must be closed. Entry names and directions do not matter.
        var (first, second, third) = LastThreeClosedPositions.Find(source, barNum);
        return first is not null && second is not null && third is not null
            && first.Profit() < 0 && second.Profit() < 0 && third.Profit() < 0;
    }
}
