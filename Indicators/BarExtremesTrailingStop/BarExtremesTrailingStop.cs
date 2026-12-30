using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bar Extremes Trailing Stop", "Стоп по экстремумам с шагом")]
[HelperName("Bar Extremes Trailing Stop", Language = Constants.En)]
[HelperName("Стоп по экстремумам с шагом", Language = Constants.Ru)]
[BlockDescription(nameof(BarExtremesTrailingStop))]
[BlockHelperDescription(nameof(BarExtremesTrailingStop), Constants.Ru)]
[BlockHelperDescription(nameof(BarExtremesTrailingStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarExtremesTrailingStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(BarExtremesTrailingStop) + "." + nameof(BarsCount))]
    [HelperName("Previous bars", Constants.En)]
    [HelperName("Предыдущие свечи", Constants.Ru)]
    [BlockDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsCount))]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsCount), Constants.Ru)]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsCount), Constants.En)]
    [HandlerParameter(true, "4", Min = "1", Max = "25", Step = "1", Name = "BarsCount")]
    public int BarsCount { get; set; } = 4;

    [BlockParameterName(nameof(BarExtremesTrailingStop) + "." + nameof(BarsForStopStep))]
    [HelperName("Bars with unchanged stop", Constants.En)]
    [HelperName("Свечей без изменения стопа", Constants.Ru)]
    [BlockDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsForStopStep))]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsForStopStep), Constants.Ru)]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(BarsForStopStep), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", Name = "BarsForStopStep")]
    public int BarsForStopStep { get; set; } = 0;

    [BlockParameterName(nameof(BarExtremesTrailingStop) + "." + nameof(StopLoss))]
    [HelperName("Initial stop, %", Constants.En)]
    [HelperName("Начальный стоп, %", Constants.Ru)]
    [BlockDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "0.6", Step = "0.1", Name = "StopLoss")]
    public double StopLoss { get; set; } = 0.5;

    [BlockParameterName(nameof(BarExtremesTrailingStop) + "." + nameof(StopStep))]
    [HelperName("Step size, %", Constants.En)]
    [HelperName("Шаг переноса, %", Constants.Ru)]
    [BlockDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopStep))]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopStep), Constants.Ru)]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(StopStep), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "0.5", Step = "0.05", Name = "StopStep")]
    public double StopStep { get; set; } = 0;

    [BlockParameterName(nameof(BarExtremesTrailingStop) + "." + nameof(TrailEnable))]
    [HelperName("Trailing threshold, %", Constants.En)]
    [HelperName("Порог сопровождения, %", Constants.Ru)]
    [BlockDescription(nameof(BarExtremesTrailingStop) + "." + nameof(TrailEnable))]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(TrailEnable), Constants.Ru)]
    [BlockHelperDescription(nameof(BarExtremesTrailingStop) + "." + nameof(TrailEnable), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "0.6", Step = "0.1", Name = "TrailEnable")]
    public double TrailEnable { get; set; } = 0.5;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        ArgumentOutOfRangeException.ThrowIfLessThan(BarsCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(BarsForStopStep);
        double loss = Setting(StopLoss, 10, 0.1, 0.6, nameof(StopLoss));
        double threshold = Setting(TrailEnable, 10, 0.1, 0.6, nameof(TrailEnable));
        double step = Setting(StopStep, 20, 0, 0.5, nameof(StopStep));

        bool buy = position.IsLong;
        double sign = buy ? 1 : -1;
        double entry = position.EntryPrice;
        double stop = position.GetStop(barNum);
        double level = entry - sign * (entry * (loss / 100));
        if (stop != 0 && double.IsFinite(stop))
            level = buy ? Math.Max(level, stop) : Math.Min(level, stop);

        // BarsCount measures the lookback from this bar. Include the
        // current extreme as well, even when the window spans the entry.
        if (position.OpenMFEPct(barNum) > threshold)
        {
            var prices = buy ? position.Security.LowPrices : position.Security.HighPrices;
            int first = Math.Max(0, barNum - BarsCount);
            double extreme = prices[first];
            for (int i = first + 1; i <= barNum; i++)
                extreme = buy ? Math.Min(extreme, prices[i]) : Math.Max(extreme, prices[i]);
            if (double.IsFinite(extreme))
                level = buy ? Math.Max(level, extreme) : Math.Min(level, extreme);
        }

        // Count actual stop levels, not hypothetical earlier outputs.
        // A step can tighten the initial stop before trailing activates.
        if (step > 0 && BarsForStopStep > 0 && stop != 0 && double.IsFinite(stop)
            && barNum >= BarsForStopStep)
        {
            for (int i = 1; i < BarsForStopStep; ++i)
                if (position.GetStop(barNum - i) != stop)
                    return level;
            level += sign * Math.Abs(level) * (step / 100);
        }
        return level;
    }

    private static double Setting(double value, int scale, double min, double max, string parameter)
    {
        // Remove drift from repeated control-pane increments only at grid
        // values. Keep both MFE and intentionally off-grid settings intact.
        double nearest = Math.Round(value * scale) / scale;
        if (Math.Abs(nearest - value) <= 3e-16)
            value = nearest;
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentOutOfRangeException(parameter);
        return value;
    }
}
