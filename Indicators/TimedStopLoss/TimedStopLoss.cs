using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two-Stage Stop by Bar Count", "Стоп по числу баров")]
[HelperName("Two-Stage Stop by Bar Count", Language = Constants.En)]
[HelperName("Стоп по числу баров", Language = Constants.Ru)]
[BlockDescription(nameof(TimedStopLoss))]
[BlockHelperDescription(nameof(TimedStopLoss), Constants.Ru)]
[BlockHelperDescription(nameof(TimedStopLoss), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TimedStopLoss : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(TimedStopLoss) + "." + nameof(StopLoss))]
    [HelperName("First distance", Constants.En)]
    [HelperName("Первое расстояние", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "200", Min = "10", Max = "200", Step = "10", Name = "StopLoss")]
    public double StopLoss { get; set; } = 200;

    [BlockParameterName(nameof(TimedStopLoss) + "." + nameof(StopLoss2))]
    [HelperName("Second distance", Constants.En)]
    [HelperName("Второе расстояние", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2))]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2), Constants.En)]
    [HandlerParameter(true, "400", Min = "10", Max = "400", Step = "10", Name = "StopLoss2")]
    public double StopLoss2 { get; set; } = 400;

    [BlockParameterName(nameof(TimedStopLoss) + "." + nameof(StopLoss2Bars))]
    [HelperName("Bars after entry", Constants.En)]
    [HelperName("Баров после входа", Constants.Ru)]
    [BlockDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2Bars))]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2Bars), Constants.Ru)]
    [BlockHelperDescription(nameof(TimedStopLoss) + "." + nameof(StopLoss2Bars), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "10", Step = "1", Name = "StopLoss2Bars")]
    public int StopLoss2Bars { get; set; } = 5;

    // The entry bar is bar zero. The first distance also applies on the
    // last bar of the waiting period. A scale-in does not restart the count.
    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (!double.IsFinite(StopLoss) || StopLoss < 10 || StopLoss > 200)
            throw new ArgumentOutOfRangeException(nameof(StopLoss));
        if (!double.IsFinite(StopLoss2) || StopLoss2 < 10 || StopLoss2 > 400)
            throw new ArgumentOutOfRangeException(nameof(StopLoss2));
        if (StopLoss2Bars is < 2 or > 10)
            throw new ArgumentOutOfRangeException(nameof(StopLoss2Bars));

        long age = (long)barNum - position.EntryBarNum;
        double distance = age > StopLoss2Bars ? StopLoss2 : StopLoss;
        // Both levels use the first fill, even if the average price changes.
        double level = position.EntryPrice + (position.IsLong ? -distance : distance);
        return double.IsFinite(level) ? level : double.NaN;
    }
}
