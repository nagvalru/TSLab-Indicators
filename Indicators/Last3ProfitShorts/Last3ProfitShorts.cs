using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Three Consecutive Profitable Short Positions", "Три прибыльные короткие позиции подряд")]
[HelperName("Three Consecutive Profitable Short Positions", Language = Constants.En)]
[HelperName("Три прибыльные короткие позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last3ProfitShorts))]
[BlockHelperDescription(nameof(Last3ProfitShorts), Constants.Ru)]
[BlockHelperDescription(nameof(Last3ProfitShorts), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last3ProfitShorts : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        var (first, second, third) = LastThreeClosedPositions.Find(source, barNum);
        return first is { IsShort: true } && second is { IsShort: true } && third is { IsShort: true }
            && first.Profit() > 0 && second.Profit() > 0 && third.Profit() > 0;
    }
}
