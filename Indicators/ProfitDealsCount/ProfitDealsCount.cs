using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Total Winning Trades", "Всего прибыльных сделок")]
[HelperName("Total Winning Trades", Language = Constants.En)]
[HelperName("Всего прибыльных сделок", Language = Constants.Ru)]
[BlockDescription(nameof(ProfitDealsCount))]
[BlockHelperDescription(nameof(ProfitDealsCount), Constants.Ru)]
[BlockHelperDescription(nameof(ProfitDealsCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ProfitDealsCount : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Count completed positions, including all exits on this bar.
        // A loss ends a winning streak but does not erase earlier wins.
        int wins = 0;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            int exit = position.ExitBarNum;
            if (exit >= 0 && exit <= barNum && position.Profit() > 0)
                wins++;
        }

        return wins;
    }
}
