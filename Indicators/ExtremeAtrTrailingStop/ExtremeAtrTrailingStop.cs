using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("ATR Stop from the Position High or Low", "Стоп по ATR от экстремума позиции")]
[HelperName("ATR Stop from the Position High or Low", Language = Constants.En)]
[HelperName("Стоп по ATR от экстремума позиции", Language = Constants.Ru)]
[BlockDescription(nameof(ExtremeAtrTrailingStop))]
[BlockHelperDescription(nameof(ExtremeAtrTrailingStop), Constants.Ru)]
[BlockHelperDescription(nameof(ExtremeAtrTrailingStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExtremeAtrTrailingStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRcoef))]
    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRcoef))]
    [BlockHelperDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRcoef), Constants.Ru)]
    [BlockHelperDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRcoef), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "7", Step = "0.1", Name = "ATRcoef")]
    public double ATRcoef { get; set; } = 2;

    [BlockParameterName(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRperiod))]
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRperiod))]
    [BlockHelperDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(ExtremeAtrTrailingStop) + "." + nameof(ATRperiod), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "50", Step = "5", Name = "ATRperiod")]
    public int ATRperiod { get; set; } = 5;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int first = position.EntryBarNum;
        if (first < 0 || first > barNum) return 0;
        if (ATRperiod is < 5 or > 50)
            throw new ArgumentOutOfRangeException(nameof(ATRperiod));

        // Repeated clicks add a binary approximation of 0.1. Remove
        // accumulated drift only next to a declared tick, before validation.
        double multiplier = ATRcoef;
        double tick = Math.Round(multiplier * 10) / 10;
        if (Math.Abs(multiplier - tick) <= 2e-15 * Math.Max(1, Math.Abs(tick)))
            multiplier = tick;
        if (!double.IsFinite(multiplier) || multiplier is < 1 or > 7)
            throw new ArgumentOutOfRangeException(nameof(ATRcoef));

        // No previous close on bar zero. A missing range or extreme cannot
        // justify a new stop. Keep the one in force, or zero if none exists.
        double current = position.GetStop(barNum);
        if (!double.IsFinite(current)) current = 0;
        var security = position.Security;
        if (barNum == 0 || security == null) return current;
        var high = security.HighPrices;
        var low = security.LowPrices;
        var close = security.ClosePrices;
        if (high == null || low == null || close == null ||
            barNum >= high.Count || barNum >= low.Count || barNum > close.Count)
            return current;

        // Average only complete true ranges, including gaps in both directions.
        // Re-read the bounded window on each call, even on the same bar:
        // the instrument or the quotes may have changed.
        int count = Math.Min(ATRperiod, barNum);
        double total = 0;
        for (int i = barNum - count + 1; i <= barNum; i++)
        {
            double h = high[i], l = low[i], prior = close[i - 1];
            if (l > h || !double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(prior))
                return current;
            total += Math.Max(h, prior) - Math.Min(l, prior);
        }

        // The extreme is measured from entry, independently of the ATR period.
        bool buy = position.IsLong;
        int index = buy ? position.FindHighBar(barNum) : position.FindLowBar(barNum);
        if (index < first || index > barNum) return current;
        double distance = total / count * multiplier;
        double level = buy ? high[index] - distance : low[index] + distance;
        if (!double.IsFinite(level)) return current;

        // Only a working stop restricts movement. Plotting the level alone
        // does not submit an order or carry a previous plotted value forward.
        if (current == 0) return level;
        return buy ? Math.Max(level, current) : Math.Min(level, current);
    }
}
