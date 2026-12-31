using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Shortening Lookback Stop", "Стоп с сокращением периода")]
[HelperName("Shortening Lookback Stop", Language = Constants.En)]
[HelperName("Стоп с сокращением периода", Language = Constants.Ru)]
[BlockDescription(nameof(ShrinkingWindowStop))]
[BlockHelperDescription(nameof(ShrinkingWindowStop), Constants.Ru)]
[BlockHelperDescription(nameof(ShrinkingWindowStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ShrinkingWindowStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(ShrinkingWindowStop) + "." + nameof(InitialBars))]
    [HelperName("Bars at entry", Constants.En)]
    [HelperName("Свечей при входе", Constants.Ru)]
    [BlockDescription(nameof(ShrinkingWindowStop) + "." + nameof(InitialBars))]
    [BlockHelperDescription(nameof(ShrinkingWindowStop) + "." + nameof(InitialBars), Constants.Ru)]
    [BlockHelperDescription(nameof(ShrinkingWindowStop) + "." + nameof(InitialBars), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "20", Step = "1", Name = "InitialBars")]
    public int InitialBars { get; set; } = 10;

    [BlockParameterName(nameof(ShrinkingWindowStop) + "." + nameof(MaxStopLoss))]
    [HelperName("Max. distance from entry", Constants.En)]
    [HelperName("Макс. отступ от входа", Constants.Ru)]
    [BlockDescription(nameof(ShrinkingWindowStop) + "." + nameof(MaxStopLoss))]
    [BlockHelperDescription(nameof(ShrinkingWindowStop) + "." + nameof(MaxStopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(ShrinkingWindowStop) + "." + nameof(MaxStopLoss), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "500", Step = "1", Name = "MaxStopLoss")]
    public double MaxStopLoss { get; set; }

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int entryBar = position.EntryBarNum;
        if (entryBar < 0 || barNum < entryBar) return 0;

        if (InitialBars is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(InitialBars));
        if (!double.IsFinite(MaxStopLoss) || MaxStopLoss is < 0 or > 500)
            throw new ArgumentOutOfRangeException(nameof(MaxStopLoss));

        bool buy = position.IsLong;
        var security = position.Security;
        var prices = buy ? security.LowPrices : security.HighPrices;
        double stop = position.GetStop(barNum);
        if (!double.IsFinite(stop)) stop = 0;
        if (barNum >= prices.Count) return stop;

        // Shrink the requested window first. Then clip the actual range to the available bars.
        int length = Math.Max(1, InitialBars - (barNum - entryBar));
        int first = Math.Max(0, barNum - (length - 1));
        double price = prices[first];
        for (int j = first + 1; j <= barNum; j++)
            price = buy ? Math.Min(price, prices[j]) : Math.Max(price, prices[j]);
        if (!double.IsFinite(price)) return stop;

        if (MaxStopLoss > 0)
        {
            double entry = position.EntryPrice;
            if (!double.IsFinite(entry)) return stop;
            price = buy ? Math.Max(price, entry - MaxStopLoss) : Math.Min(price, entry + MaxStopLoss);
        }
        return stop == 0 ? price : buy ? Math.Max(stop, price) : Math.Min(stop, price);
    }
}
