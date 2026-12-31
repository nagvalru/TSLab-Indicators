using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Trailing Stop in Price Units", "Следящий стоп в единицах цены")]
[HelperName("Trailing Stop in Price Units", Language = Constants.En)]
[HelperName("Следящий стоп в единицах цены", Language = Constants.Ru)]
[BlockDescription(nameof(AdjustedPriceTrailingStop))]
[BlockHelperDescription(nameof(AdjustedPriceTrailingStop), Constants.Ru)]
[BlockHelperDescription(nameof(AdjustedPriceTrailingStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdjustedPriceTrailingStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(AdjustedPriceTrailingStop) + "." + nameof(StopLoss))]
    [HelperName("Initial distance", Constants.En)]
    [HelperName("Начальный отступ", Constants.Ru)]
    [BlockDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "150", Min = "10", Max = "600", Step = "10", Name = "StopLoss")]
    public double StopLoss { get; set; } = 150;

    [BlockParameterName(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailEnable))]
    [HelperName("Activation threshold", Constants.En)]
    [HelperName("Порог переноса", Constants.Ru)]
    [BlockDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailEnable))]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailEnable), Constants.Ru)]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailEnable), Constants.En)]
    [HandlerParameter(true, "50", Min = "10", Max = "600", Step = "10", Name = "TrailEnable")]
    public double TrailEnable { get; set; } = 50;

    [BlockParameterName(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailLoss))]
    [HelperName("Trailing distance", Constants.En)]
    [HelperName("Отступ после переноса", Constants.Ru)]
    [BlockDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailLoss))]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(TrailLoss), Constants.En)]
    [HandlerParameter(true, "50", Min = "10", Max = "800", Step = "10", Name = "TrailLoss")]
    public double TrailLoss { get; set; } = 50;

    [BlockParameterName(nameof(AdjustedPriceTrailingStop) + "." + nameof(UseCalcPrice))]
    [HelperName("Use calculated entry price", Constants.En)]
    [HelperName("Учитывать расчётную цену", Constants.Ru)]
    [BlockDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(UseCalcPrice))]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(UseCalcPrice), Constants.Ru)]
    [BlockHelperDescription(nameof(AdjustedPriceTrailingStop) + "." + nameof(UseCalcPrice), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "UseCalcPrice")]
    public bool UseCalcPrice { get; set; }

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int first = position.EntryBarNum;
        if (first < 0 || first > barNum) return 0;

        if (!double.IsFinite(StopLoss) || StopLoss is < 10 or > 600)
            throw new ArgumentOutOfRangeException(nameof(StopLoss));
        if (!double.IsFinite(TrailEnable) || TrailEnable is < 10 or > 600)
            throw new ArgumentOutOfRangeException(nameof(TrailEnable));
        if (!double.IsFinite(TrailLoss) || TrailLoss is < 10 or > 800)
            throw new ArgumentOutOfRangeException(nameof(TrailLoss));

        double active = position.GetStop(barNum);
        if (!double.IsFinite(active)) active = 0;
        double entry = position.EntryPrice;
        if (!double.IsFinite(entry)) return active;

        // Measure the movement in the direction of the open position.
        // Only the excursion uses the optional reference price.
        int direction = position.IsLong ? 1 : -1;
        double move = position.OpenMFE(barNum);
        if (UseCalcPrice)
        {
            double reference = TSLab.Script.Handlers.CalcEntryPrice.EntryPrice(position, barNum);
            move += direction * (entry - reference);
        }

        // At equality keep the initial distance. A wide trailing distance
        // must never loosen the initial stop or a tighter working stop.
        double offset = -StopLoss;
        if (double.IsFinite(move) && move > TrailEnable)
            offset = Math.Max(offset, move - TrailLoss);
        double level = entry + direction * offset;
        if (!double.IsFinite(level)) return active;
        if (active == 0) return level;
        return direction > 0 ? Math.Max(level, active) : Math.Min(level, active);
    }
}
