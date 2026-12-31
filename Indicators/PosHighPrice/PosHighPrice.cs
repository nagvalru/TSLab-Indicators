using System;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Position High", "Максимум позиции")]
[HelperName("Position High", Language = Constants.En)]
[HelperName("Максимум позиции", Language = Constants.Ru)]
[BlockDescription(nameof(PosHighPrice))]
[BlockHelperDescription(nameof(PosHighPrice), Constants.Ru)]
[BlockHelperDescription(nameof(PosHighPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PosHighPrice : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    public double Execute(IPosition? position, int barNum)
    {
        // Check the requested bar even if the caller passes a closed position.
        if (position == null || barNum < 0 || position.EntryBarNum < 0 ||
            barNum < position.EntryBarNum || !position.IsActiveForBar(barNum))
            return 0d;

        var highs = position.Security.HighPrices;
        if (barNum >= highs.Count)
            return 0d;

        // FindHighBar can start over at a scale-in. Keep the high from the
        // original entry even when the size of the position increases.
        foreach (var change in position.ChangeInfos)
        {
            if (change.EntryBarNum < position.EntryBarNum || change.EntryBarNum > barNum)
                continue;

            double high = highs[position.EntryBarNum];
            for (int i = position.EntryBarNum + 1; i <= barNum; i++)
                high = Math.Max(high, highs[i]);
            return high;
        }

        // Both directions use the high of the entire entry candle.
        int index = position.FindHighBar(barNum);
        return index >= position.EntryBarNum && index <= barNum ? highs[index] : 0d;
    }
}
