using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Stop Loss with Break-Even Trigger", "Стоп с переносом в безубыток")]
[HelperName("Stop Loss with Break-Even Trigger", Language = Constants.En)]
[HelperName("Стоп с переносом в безубыток", Language = Constants.Ru)]
[BlockDescription(nameof(ProtectedBreakEvenPoints))]
[BlockHelperDescription(nameof(ProtectedBreakEvenPoints), Constants.Ru)]
[BlockHelperDescription(nameof(ProtectedBreakEvenPoints), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ProtectedBreakEvenPoints : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(ProtectedBreakEvenPoints) + "." + nameof(NoLoss))]
    [HelperName("Offset from entry", Constants.En)]
    [HelperName("Отступ от цены входа", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(NoLoss))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(NoLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(NoLoss), Constants.En)]
    [HandlerParameter(true, "100", Min = "10", Max = "200", Step = "10", Name = "NoLoss")]
    public double NoLoss { get; set; } = 100;

    [BlockParameterName(nameof(ProtectedBreakEvenPoints) + "." + nameof(Profit))]
    [HelperName("Activation threshold", Constants.En)]
    [HelperName("Порог переноса", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(Profit))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(Profit), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(Profit), Constants.En)]
    [HandlerParameter(true, "400", Min = "10", Max = "500", Step = "10", Name = "Profit")]
    public double Profit { get; set; } = 400;

    [BlockParameterName(nameof(ProtectedBreakEvenPoints) + "." + nameof(StopLoss))]
    [HelperName("Initial stop distance", Constants.En)]
    [HelperName("Расстояние до начального стопа", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPoints) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "200", Min = "10", Max = "500", Step = "10", Name = "StopLoss")]
    public double StopLoss { get; set; } = 200;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (!double.IsFinite(NoLoss) || NoLoss < 10 || NoLoss > 200)
            throw new ArgumentOutOfRangeException(nameof(NoLoss));
        if (!double.IsFinite(Profit) || Profit < 10 || Profit > 500)
            throw new ArgumentOutOfRangeException(nameof(Profit));

        if (!double.IsFinite(StopLoss) || StopLoss < 10 || StopLoss > 500)
            throw new ArgumentOutOfRangeException(nameof(StopLoss));

        // OpenMFE retains the best move since entry. A touch of Profit
        // leaves the initial stop in force, even on the entry bar.
        double excursion = position.OpenMFE(barNum);
        if (!double.IsFinite(excursion))
            return double.NaN;

        // Distances are in price units. A short position reverses both signs.
        double distance = excursion > Profit ? NoLoss : -StopLoss;
        double stop = position.EntryPrice + (position.IsLong ? distance : -distance);
        return double.IsFinite(stop) ? stop : double.NaN;
    }
}
