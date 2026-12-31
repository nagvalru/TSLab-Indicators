using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Trailing Stop Based on Bar Price", "Следящий стоп от цены свечи")]
[HelperName("Trailing Stop Based on Bar Price", Language = Constants.En)]
[HelperName("Следящий стоп от цены свечи", Language = Constants.Ru)]
[BlockDescription(nameof(PriceBasedTrailingStop))]
[BlockHelperDescription(nameof(PriceBasedTrailingStop), Constants.Ru)]
[BlockHelperDescription(nameof(PriceBasedTrailingStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PriceBasedTrailingStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(PriceBasedTrailingStop) + "." + nameof(TrailLoss))]
    [HelperName("Trailing distance", Constants.En)]
    [HelperName("Отступ", Constants.Ru)]
    [BlockDescription(nameof(PriceBasedTrailingStop) + "." + nameof(TrailLoss))]
    [BlockHelperDescription(nameof(PriceBasedTrailingStop) + "." + nameof(TrailLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(PriceBasedTrailingStop) + "." + nameof(TrailLoss), Constants.En)]
    [HandlerParameter(true, "50", Min = "10", Max = "600", Step = "10", Name = "TrailLoss")]
    public double TrailLoss { get; set; } = 50;

    [BlockParameterName(nameof(PriceBasedTrailingStop) + "." + nameof(UseHighOrLow))]
    [HelperName("Bar price", Constants.En)]
    [HelperName("Цена свечи", Constants.Ru)]
    [BlockDescription(nameof(PriceBasedTrailingStop) + "." + nameof(UseHighOrLow))]
    [BlockHelperDescription(nameof(PriceBasedTrailingStop) + "." + nameof(UseHighOrLow), Constants.Ru)]
    [BlockHelperDescription(nameof(PriceBasedTrailingStop) + "." + nameof(UseHighOrLow), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1", Max = "1", Step = "1", Name = "UseHighOrLow")]
    public int UseHighOrLow { get; set; } = 0;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int first = position.EntryBarNum;
        if (first < 0 || first > barNum) return 0;
        if (!double.IsFinite(TrailLoss) || TrailLoss is < 10 or > 600)
            throw new ArgumentOutOfRangeException(nameof(TrailLoss));
        if (UseHighOrLow is < -1 or > 1)
            throw new ArgumentOutOfRangeException(nameof(UseHighOrLow));

        // A displayed line alone is not a working order. Only the stop
        // reported by this position can constrain a later calculation.
        double active = position.GetStop(barNum);
        if (!double.IsFinite(active)) active = 0;
        var security = position.Security;
        if (security == null) return active;

        // The choice of field is independent of the direction of the trade.
        // Start on the entry bar. A missing quote cannot justify a new stop.
        var prices = UseHighOrLow switch
        {
            1 => security.HighPrices,
            -1 => security.LowPrices,
            _ => security.ClosePrices
        };
        if (prices == null || barNum >= prices.Count || !double.IsFinite(prices[barNum]))
            return active;

        bool buy = position.IsLong;
        double level = prices[barNum] + (buy ? -TrailLoss : TrailLoss);
        if (!double.IsFinite(level)) return active;
        if (active == 0) return level;
        return buy ? Math.Max(level, active) : Math.Min(level, active);
    }
}
