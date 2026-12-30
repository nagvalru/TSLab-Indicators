using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Profit per Contract", "Прибыль на контракт")]
[HelperName("Profit per Contract", Language = Constants.En)]
[HelperName("Прибыль на контракт", Language = Constants.Ru)]
[BlockDescription(nameof(PositionProfitPerContract))]
[BlockHelperDescription(nameof(PositionProfitPerContract), Constants.Ru)]
[BlockHelperDescription(nameof(PositionProfitPerContract), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PositionProfitPerContract : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    public double Execute(IPosition? position, int barNum)
    {
        // A market entry block supplies null before entry and after the exit.
        // An explicitly supplied position may already have a future exit.
        if (position == null || barNum < 0 || barNum < position.EntryBarNum)
            return 0d;

        bool open = position.IsActiveForBar(barNum);
        if (!open && (position.IsActive || position.ExitBarNum < position.EntryBarNum ||
                      barNum < position.ExitBarNum))
            return 0d;

        // OpenProfit belongs only to the current balance. For a short the
        // quantity is negative, but the P&L already includes the direction.
        double lots = open ? Math.Abs(position.GetShares(barNum)) : OpenedLots(position);
        double lotSize = position.Security.LotSize;
        double contracts = lots * lotSize;
        if (!(lotSize > 0) || !(contracts > 0) || !double.IsFinite(contracts))
            return 0d;

        double profit = open ? position.OpenProfit(barNum) : position.Profit();
        double result = profit / contracts;
        return double.IsFinite(result) ? result : 0d;
    }

    private static double OpenedLots(IPosition position)
    {
        // Profit() covers the entire trade including partial exits and fees.
        // Count each opened lot once, even if it was sold before the final exit.
        double lots = Math.Abs(position.SharesOrigin);
        foreach (var change in position.ChangeInfos)
            if (change.EntryBarNum >= position.EntryBarNum && change.EntryBarNum <= position.ExitBarNum)
                lots += Math.Abs(change.SharesChange);
        return lots;
    }
}
