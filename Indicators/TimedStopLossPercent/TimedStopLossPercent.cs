using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two-Stage Percentage Stop", "Процентный стоп по числу баров")]
[HelperName("Two-Stage Percentage Stop", Language = Constants.En)]
[HelperName("Процентный стоп по числу баров", Language = Constants.Ru)]
[BlockDescription(nameof(TimedStopLossPercent))]
[BlockHelperDescription(nameof(TimedStopLossPercent), Constants.Ru)]
[BlockHelperDescription(nameof(TimedStopLossPercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TimedStopLossPercent : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(TimedStopLossPercent) + "." + nameof(StopLoss))]
    [HelperName("First distance, %", Constants.En)]
    [HelperName("Первое расстояние, %", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0.1", Max = "1", Step = "0.1", Name = "StopLoss")]
    public double StopLoss { get; set; } = 0.1;

    [BlockParameterName(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2))]
    [HelperName("Second distance, %", Constants.En)]
    [HelperName("Второе расстояние, %", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2))]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0.1", Max = "1", Step = "0.1", Name = "StopLoss2")]
    public double StopLoss2 { get; set; } = 0.3;

    [BlockParameterName(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2Bars))]
    [HelperName("Bars after entry", Constants.En)]
    [HelperName("Баров после входа", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2Bars))]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2Bars), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLossPercent) + "." + nameof(StopLoss2Bars), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "10", Step = "1", Name = "StopLoss2Bars")]
    public int StopLoss2Bars { get; set; } = 5;

    // The entry bar is bar zero. The first distance also applies on the
    // last bar of the waiting period. A scale-in does not restart the count.
    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        double first = Percentage(StopLoss, nameof(StopLoss));
        double second = Percentage(StopLoss2, nameof(StopLoss2));
        if (StopLoss2Bars is < 2 or > 10)
            throw new ArgumentOutOfRangeException(nameof(StopLoss2Bars));

        long age = (long)barNum - position.EntryBarNum;
        double fraction = (age > StopLoss2Bars ? second : first) / 100;
        double entry = position.EntryPrice;
        // The stop is relative to the first fill, never to the previous level.
        // Avoid rounding a multiplier near 1. The exit block handles tick size.
        double level = Math.FusedMultiplyAdd(entry, position.IsLong ? -fraction : fraction, entry);
        return double.IsFinite(level) ? level : double.NaN;
    }

    private static double Percentage(double value, string name)
    {
        // Repeated panel steps of 0.1 may miss a tenth by a few binary digits.
        // Correct only that drift, retaining values typed between the steps.
        double nearest = Math.Round(value * 10) / 10;
        if (Math.Abs(nearest - value) <= 3e-16)
            value = nearest;
        if (!(value >= 0.1 && value <= 1))
            throw new ArgumentOutOfRangeException(name);
        return value;
    }
}
