using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Fixed-Distance Stop", "Стоп на фиксированном расстоянии")]
[HelperName("Fixed-Distance Stop", Language = Constants.En)]
[HelperName("Стоп на фиксированном расстоянии", Language = Constants.Ru)]
[BlockDescription(nameof(FixedStopLoss))]
[BlockHelperDescription(nameof(FixedStopLoss), Constants.Ru)]
[BlockHelperDescription(nameof(FixedStopLoss), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FixedStopLoss : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(FixedStopLoss) + "." + nameof(StopLoss))]
    [HelperName("Stop distance", Constants.En)]
    [HelperName("Расстояние до стопа", Constants.Ru)]
    [BlockDescription(nameof(FixedStopLoss) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(FixedStopLoss) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(FixedStopLoss) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "300", Min = "10", Max = "500", Step = "10", Name = "StopLoss")]
    public double StopLoss { get; set; } = 300;

    // A cached position can refer to an earlier or later trade. Only return
    // the stop while this position is open on the requested bar.
    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (!double.IsFinite(StopLoss) || StopLoss < 10 || StopLoss > 500)
            throw new ArgumentOutOfRangeException(nameof(StopLoss));

        // Use the first fill, not the average price after a scale-in.
        // Leave the actual price unrounded. The exit block handles tick size.
        double level = position.EntryPrice + (position.IsLong ? -StopLoss : StopLoss);
        return double.IsFinite(level) ? level : double.NaN;
    }
}
