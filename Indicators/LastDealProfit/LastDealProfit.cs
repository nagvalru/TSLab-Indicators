using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Profit of the Last Closed Position", "Прибыль последней закрытой позиции")]
[HelperName("Profit of the Last Closed Position", Language = Constants.En)]
[HelperName("Прибыль последней закрытой позиции", Language = Constants.Ru)]
[BlockDescription(nameof(LastDealProfit))]
[BlockHelperDescription(nameof(LastDealProfit), Constants.Ru)]
[BlockHelperDescription(nameof(LastDealProfit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LastDealProfit : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        var position = positions.GetLastPositionClosed(barNum);
        if (position is null)
            return 0;

        int exit = position.ExitBarNum;
        return exit >= 0 && exit <= barNum ? position.Profit() : 0;
    }
}
