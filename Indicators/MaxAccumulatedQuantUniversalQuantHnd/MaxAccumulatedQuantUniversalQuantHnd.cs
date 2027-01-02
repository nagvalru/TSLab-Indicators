using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Trade Volume in the Peak Cluster", "Объём сделок в выбранном кластере")]
[HelperName("Trade Volume in the Peak Cluster", Language = Constants.En)]
[HelperName("Объём сделок в выбранном кластере", Language = Constants.Ru)]
[BlockDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd))]
[BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd), Constants.Ru)]
[BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "ResetPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxAccumulatedQuantUniversalQuantHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Select cluster by", Constants.En)]
    [HelperName("Выбирать кластер по объёму", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(InDirection))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(InDirection), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(InDirection), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection InDirection { get; set; } = TradeDirection.Unknown;

    [HelperName("Reset on a new day", Constants.En)]
    [HelperName("Сброс в начале дня", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(NewDayReset))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(NewDayReset), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(NewDayReset), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool NewDayReset { get; set; } = true;

    [HelperName("Volume to return", Constants.En)]
    [HelperName("Показывать объём", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(OutDirection))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(OutDirection), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(OutDirection), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection OutDirection { get; set; } = TradeDirection.Unknown;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantUniversalQuantHnd) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool UseDayNotBars { get; set; } = true;

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> resetPeriods)
    {
        ArgumentNullException.ThrowIfNull(source);
        var side = InDirection;
        var output = OutDirection;
        bool days = UseDayNotBars, resetAtMidnight = NewDayReset;
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(resetPeriods);
        ArgumentNullException.ThrowIfNull(Context);
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(InDirection));
        if (output is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(OutDirection));

        // Both keys are fixed for the full input. Use the same width rounding as the
        // upstream handler so a fractional width cannot look up a different table.
        double length = resetPeriods.Count == 0 ? 1 : resetPeriods[0];
        if (!double.IsFinite(length) || Math.Round(length, MidpointRounding.ToEven) > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(resetPeriods));
        int period = length <= 1 ? 1 : (int)Math.Round(length, MidpointRounding.ToEven);
        var rows = ClasteredBarsHnd.Read(Context, source, widths.Count == 0 ? 1 : widths[0]);
        var bars = source.Bars;
        if (rows == null || rows.Count != bars.Count)
            throw new InvalidOperationException("Calculate cluster volumes for this instrument and width first.");

        var result = new double[rows.Count];
        var totals = new Dictionary<decimal, (decimal Buy, decimal Sell, decimal Total)>();
        int used = 0;
        decimal maximum = 0, selected = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var row = rows[i];
            if (row.Date != bars[i].Date)
                throw new InvalidOperationException("Cluster timestamps do not match the input bars.");

            // Count dates present in the data. A day boundary can truncate a group
            // of bars, but must not shorten a multi-day period to just one day.
            bool newDate = i > 0 && row.Date.Date != rows[i - 1].Date.Date;
            bool nextUnit = !days || i == 0 || newDate;
            if ((nextUnit && used == period) || (!days && resetAtMidnight && newDate))
            {
                totals.Clear();
                used = 0;
                maximum = 0;
            }
            if (nextUnit) used++;

            // Keep every component, including trades before a cluster became the leader.
            // Quantities never decrease within a period. Only updated levels can overtake it.
            foreach (var (level, volume) in row.Levels)
            {
                totals.TryGetValue(level, out var sum);
                sum.Buy += volume.Buy;
                sum.Sell += volume.Sell;
                sum.Total += volume.Buy + volume.Sell + volume.Unknown;
                totals[level] = sum;
                decimal score = ReadVolume(sum, side);
                if (score > maximum || (score == maximum && level < selected))
                {
                    maximum = score;
                    selected = level;
                }
            }

            // The other side may have changed without affecting the ranking.
            result[i] = maximum == 0 ? 0 : (double)ReadVolume(totals[selected], output);
        }
        return result;
    }

    private static decimal ReadVolume((decimal Buy, decimal Sell, decimal Total) sum, TradeDirection side)
        => side switch
        {
            TradeDirection.Buy => sum.Buy,
            TradeDirection.Sell => sum.Sell,
            _ => sum.Total
        };
}
