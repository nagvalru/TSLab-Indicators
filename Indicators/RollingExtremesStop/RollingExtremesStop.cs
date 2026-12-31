using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("High-Low Stop with a Distance Limit", "Стоп по экстремумам с ограничением")]
[HelperName("High-Low Stop with a Distance Limit", Language = Constants.En)]
[HelperName("Стоп по экстремумам с ограничением", Language = Constants.Ru)]
[BlockDescription(nameof(RollingExtremesStop))]
[BlockHelperDescription(nameof(RollingExtremesStop), Constants.Ru)]
[BlockHelperDescription(nameof(RollingExtremesStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RollingExtremesStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(RollingExtremesStop) + "." + nameof(Period))]
    [HelperName("Lookback bars", Constants.En)]
    [HelperName("Число свечей", Constants.Ru)]
    [BlockDescription(nameof(RollingExtremesStop) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(RollingExtremesStop) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(RollingExtremesStop) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "20", Step = "1", Name = "Period")]
    public int Period { get; set; } = 15;

    [BlockParameterName(nameof(RollingExtremesStop) + "." + nameof(MaxStopLoss))]
    [HelperName("Max. distance from entry", Constants.En)]
    [HelperName("Макс. отступ от входа", Constants.Ru)]
    [BlockDescription(nameof(RollingExtremesStop) + "." + nameof(MaxStopLoss))]
    [BlockHelperDescription(nameof(RollingExtremesStop) + "." + nameof(MaxStopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(RollingExtremesStop) + "." + nameof(MaxStopLoss), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "500", Step = "1", Name = "MaxStopLoss")]
    public double MaxStopLoss { get; set; }

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int entryBar = position.EntryBarNum;
        if (entryBar < 0 || barNum < entryBar) return 0;

        if (Period is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Period));
        if (!double.IsFinite(MaxStopLoss) || MaxStopLoss is < 0 or > 500)
            throw new ArgumentOutOfRangeException(nameof(MaxStopLoss));

        bool buy = position.IsLong;
        var security = position.Security;
        var prices = buy ? security.LowPrices : security.HighPrices;
        double stop = position.GetStop(barNum);
        if (!double.IsFinite(stop)) stop = 0;
        if (barNum >= prices.Count) return stop;

        // Include the current bar and clip the left edge to the available history.
        // On the entry bar this range may include bars before the trade.
        int first = Math.Max(0, barNum - (Period - 1));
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
