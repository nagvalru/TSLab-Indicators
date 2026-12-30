using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Percentage Stop with Break-Even Trigger", "Процентный стоп с переносом в безубыток")]
[HelperName("Percentage Stop with Break-Even Trigger", Language = Constants.En)]
[HelperName("Процентный стоп с переносом в безубыток", Language = Constants.Ru)]
[BlockDescription(nameof(ProtectedBreakEvenPercent))]
[BlockHelperDescription(nameof(ProtectedBreakEvenPercent), Constants.Ru)]
[BlockHelperDescription(nameof(ProtectedBreakEvenPercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ProtectedBreakEvenPercent : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(ProtectedBreakEvenPercent) + "." + nameof(NoLoss))]
    [HelperName("Offset from entry, %", Constants.En)]
    [HelperName("Отступ от цены входа, %", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(NoLoss))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(NoLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(NoLoss), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0.05", Max = "0.2", Step = "0.05", Name = "NoLoss")]
    public double NoLoss { get; set; } = 0.1;

    [BlockParameterName(nameof(ProtectedBreakEvenPercent) + "." + nameof(Profit))]
    [HelperName("Activation threshold, %", Constants.En)]
    [HelperName("Порог переноса, %", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(Profit))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(Profit), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(Profit), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0.2", Max = "1", Step = "0.05", Name = "Profit")]
    public double Profit { get; set; } = 0.3;

    [BlockParameterName(nameof(ProtectedBreakEvenPercent) + "." + nameof(StopLoss))]
    [HelperName("Initial stop distance, %", Constants.En)]
    [HelperName("Расстояние до начального стопа, %", Constants.Ru)]
    [BlockDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(ProtectedBreakEvenPercent) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "0.2", Min = "0.05", Max = "0.6", Step = "0.05", Name = "StopLoss")]
    public double StopLoss { get; set; } = 0.2;

    // Before activation the initial distance is measured against the trade.
    // After activation the offset is measured in the opposite direction.
    public double Execute(IPosition? position, int barNum) =>
        PercentageStop.Calculate(position, barNum, NoLoss, Profit, StopLoss);
}
