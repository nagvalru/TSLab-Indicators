using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Fixed Percentage Stop", "Стоп с фиксированным процентом")]
[HelperName("Fixed Percentage Stop", Language = Constants.En)]
[HelperName("Стоп с фиксированным процентом", Language = Constants.Ru)]
[BlockDescription(nameof(FixedPercentStop))]
[BlockHelperDescription(nameof(FixedPercentStop), Constants.Ru)]
[BlockHelperDescription(nameof(FixedPercentStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FixedPercentStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(FixedPercentStop) + "." + nameof(StopLoss))]
    [HelperName("Stop distance, %", Constants.En)]
    [HelperName("Отступ до стопа, %", Constants.Ru)]
    [BlockDescription(nameof(FixedPercentStop) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(FixedPercentStop) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(FixedPercentStop) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "0.2", Min = "0.05", Max = "0.6", Step = "0.05", Name = "StopLoss")]
    public double StopLoss { get; set; } = 0.2;

    // A cached position can refer to an earlier or later trade. Only return
    // the stop while this position is open on the requested bar.
    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        // Repeated increments of 0.05 can drift a few binary digits.
        // Adjust only values at a tick and keep intermediate settings.
        double percent = StopLoss;
        double tick = Math.Round(percent * 20) / 20;
        if (Math.Abs(percent - tick) <= 3e-16)
            percent = tick;
        if (!(percent >= 0.05 && percent <= 0.6))
            throw new ArgumentOutOfRangeException(nameof(StopLoss));

        // Measure the distance from the first fill, even after scaling in.
        // A negative quote must not reverse the protective side of the stop.
        // Leave tick-size rounding to the exit block.
        double price = position.EntryPrice;
        double signedFraction = (position.IsLong ? -percent : percent) / 100;
        double level = Math.FusedMultiplyAdd(Math.Abs(price), signedFraction, price);
        return double.IsFinite(level) ? level : double.NaN;
    }
}
