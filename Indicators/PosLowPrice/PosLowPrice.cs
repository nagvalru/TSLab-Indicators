using System;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Position Low", "Минимум позиции")]
[HelperName("Position Low", Language = Constants.En)]
[HelperName("Минимум позиции", Language = Constants.Ru)]
[BlockDescription(nameof(PosLowPrice))]
[BlockHelperDescription(nameof(PosLowPrice), Constants.Ru)]
[BlockHelperDescription(nameof(PosLowPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PosLowPrice : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    public double Execute(IPosition? position, int barNum)
    {
        // Check the requested bar even if the caller passes a closed position.
        if (position == null || barNum < 0 || position.EntryBarNum < 0 ||
            barNum < position.EntryBarNum || !position.IsActiveForBar(barNum))
            return 0d;

        var lows = position.Security.LowPrices;
        if (barNum >= lows.Count)
            return 0d;

        // Keep the original entry bar when a fill changes the position size.
        foreach (var change in position.ChangeInfos)
        {
            if (change.EntryBarNum < position.EntryBarNum || change.EntryBarNum > barNum)
                continue;

            double low = lows[position.EntryBarNum];
            for (int i = position.EntryBarNum + 1; i <= barNum; i++)
                low = Math.Min(low, lows[i]);
            return low;
        }

        // Both directions use the low of the entire entry candle.
        int index = position.FindLowBar(barNum);
        return index >= position.EntryBarNum && index <= barNum ? lows[index] : 0d;
    }
}
