using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Extreme Accumulated Cluster Delta", "Экстремум накопленной дельты по кластерам")]
[HelperName("Extreme Accumulated Cluster Delta", Language = Constants.En)]
[HelperName("Экстремум накопленной дельты по кластерам", Language = Constants.Ru)]
[BlockDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd))]
[BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd), Constants.Ru)]
[BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "ResetPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxAccumulatedQuantDeltaQuantHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    [HelperName("Reset on a new day", Constants.En)]
    [HelperName("Сброс в начале дня", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(NewDayReset))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(NewDayReset), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(NewDayReset), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool NewDayReset { get; set; } = true;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantDeltaQuantHnd) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool UseDayNotBars { get; set; } = true;

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> resetPeriods)
    {
        ArgumentNullException.ThrowIfNull(source);
        var side = Direction;
        bool days = UseDayNotBars, resetAtMidnight = NewDayReset;
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(resetPeriods);
        ArgumentNullException.ThrowIfNull(Context);
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(Direction));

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
        var totals = new Dictionary<decimal, decimal>();
        int used = 0;
        var ranked = new SortedSet<(decimal Delta, decimal Level)>();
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
                ranked.Clear();
            }
            if (nextUnit) used++;

            // A new trade can reduce the previous leader or reverse its sign.
            // Replace the old entry, keeping other levels with equal deltas.
            foreach (var (level, volume) in row.Levels)
            {
                decimal change = volume.Buy - volume.Sell;
                if (change == 0) continue;
                if (totals.TryGetValue(level, out decimal old))
                    ranked.Remove((old, level));
                decimal current = old + change;
                if (current == 0)
                    totals.Remove(level);
                else
                {
                    totals[level] = current;
                    ranked.Add((current, level));
                }
            }

            // Zero represents the absence of an imbalance in the selected direction.
            decimal high = ranked.Count == 0 ? 0 : Math.Max(0m, ranked.Max.Delta);
            decimal low = ranked.Count == 0 ? 0 : Math.Min(0m, ranked.Min.Delta);
            result[i] = (double)(side switch
            {
                TradeDirection.Buy => high,
                TradeDirection.Sell => low,
                _ => high >= -low ? high : low // Choose positive on an exact tie.
            });
        }
        return result;
    }
}
