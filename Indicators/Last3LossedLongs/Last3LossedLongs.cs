using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Three Consecutive Losing Long Positions", "Три убыточные длинные позиции подряд")]
[HelperName("Three Consecutive Losing Long Positions", Language = Constants.En)]
[HelperName("Три убыточные длинные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last3LossedLongs))]
[BlockHelperDescription(nameof(Last3LossedLongs), Constants.Ru)]
[BlockHelperDescription(nameof(Last3LossedLongs), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last3LossedLongs : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (first, second, third) = LastThreeClosedPositions.Find(source, barNum);
        return first is { IsLong: true } && second is { IsLong: true } && third is { IsLong: true }
            && first.Profit() < 0 && second.Profit() < 0 && third.Profit() < 0;
    }
}
