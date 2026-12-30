using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("ATR Stop (SMA)", "Стоп по ATR (SMA)")]
[HelperName("ATR Stop (SMA)", Language = Constants.En)]
[HelperName("Стоп по ATR (SMA)", Language = Constants.Ru)]
[BlockDescription(nameof(AtrDistanceStop))]
[BlockHelperDescription(nameof(AtrDistanceStop), Constants.Ru)]
[BlockHelperDescription(nameof(AtrDistanceStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AtrDistanceStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(AtrDistanceStop) + "." + nameof(AtrPeriod))]
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrDistanceStop) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(AtrDistanceStop) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrDistanceStop) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "200", Min = "10", Max = "300", Step = "10", Name = "AtrPeriod")]
    public int AtrPeriod { get; set; } = 200;

    [BlockParameterName(nameof(AtrDistanceStop) + "." + nameof(StopLossATR))]
    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrDistanceStop) + "." + nameof(StopLossATR))]
    [BlockHelperDescription(nameof(AtrDistanceStop) + "." + nameof(StopLossATR), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrDistanceStop) + "." + nameof(StopLossATR), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.05", Max = "2", Step = "0.05", Name = "StopLossATR")]
    public double StopLossATR { get; set; } = 1;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (AtrPeriod is < 10 or > 300)
            throw new ArgumentOutOfRangeException(nameof(AtrPeriod));

        // Repeated increments of 0.05 in the control pane may drift a few
        // ulps past a limit. Keep values intentionally set between ticks.
        double multiplier = StopLossATR;
        double tick = Math.Round(multiplier * 20) / 20;
        if (Math.Abs(multiplier - tick) <= 2e-15)
            multiplier = tick;
        if (!double.IsFinite(multiplier) || multiplier is < 0.05 or > 2)
            throw new ArgumentOutOfRangeException(nameof(StopLossATR));

        var security = position.Security;
        var high = security.HighPrices;
        var low = security.LowPrices;
        var close = security.ClosePrices;
        // A true range needs the preceding close. The first usable range
        // is on bar 1. Zero means no stop, as before an entry.
        if (barNum == 0 || barNum >= high.Count || barNum >= low.Count || barNum > close.Count)
            return 0;

        // A fresh sum is bounded by 300 bars, so calls remain independent
        // across instruments, optimization passes and out-of-order requests.
        int count = Math.Min(AtrPeriod, barNum);
        double total = 0;
        for (int i = barNum - count + 1; i <= barNum; i++)
        {
            double previous = close[i - 1];
            double h = high[i], l = low[i];
            if (h < l || !double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(previous))
                return double.NaN;
            total += Math.Max(h, previous) - Math.Min(l, previous);
        }

        // Simple mean, including the current range. The distance may widen
        // or narrow and always refers to the first fill, even after scaling in.
        double distance = total / count * multiplier;
        double level = position.EntryPrice + (position.IsLong ? -distance : distance);
        return double.IsFinite(level) ? level : double.NaN;
    }
}
