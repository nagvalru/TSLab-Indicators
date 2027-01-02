using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Price at Peak Accumulated Volume", "Цена кластера с максимальным накопленным объёмом")]
[HelperName("Price at Peak Accumulated Volume", Language = Constants.En)]
[HelperName("Цена кластера с максимальным накопленным объёмом", Language = Constants.Ru)]
[BlockDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd))]
[BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd), Constants.Ru)]
[BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "ResetPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxAccumulatedQuantBuySellPriceHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    [HelperName("Reset on a new day", Constants.En)]
    [HelperName("Сброс в начале дня", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(NewDayReset))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(NewDayReset), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(NewDayReset), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool NewDayReset { get; set; } = true;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellPriceHnd) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool UseDayNotBars { get; set; } = true;

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> resetPeriods)
        => AccumulatedClusterPeak.Calculate(Context, source, widths, resetPeriods, Direction,
            UseDayNotBars, NewDayReset, AccumulatedClusterPeak.Output.Price);
}

// Both blocks must select the same cluster on the same bar. Compute only
// the requested series and keep all mutable state local to this invocation.
internal static class AccumulatedClusterPeak
{
    internal enum Output { Price, Lots }

    internal static IList<double> Calculate(IContext context, ISecurity source,
        IList<double> widths, IList<double> resetPeriods, TradeDirection side,
        bool days, bool resetAtMidnight, Output output)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(resetPeriods);
        ArgumentNullException.ThrowIfNull(context);
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(side));

        // Both keys are fixed for the full input. Use the same width rounding as the
        // upstream handler so a fractional width cannot look up a different table.
        double length = resetPeriods.Count == 0 ? 1 : resetPeriods[0];
        if (!double.IsFinite(length) || Math.Round(length, MidpointRounding.ToEven) > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(resetPeriods));
        int period = length <= 1 ? 1 : (int)Math.Round(length, MidpointRounding.ToEven);
        var rows = ClasteredBarsHnd.Read(context, source, widths.Count == 0 ? 1 : widths[0]);
        var bars = source.Bars;
        if (rows == null || rows.Count != bars.Count)
            throw new InvalidOperationException("Calculate cluster volumes for this instrument and width first.");

        var result = new double[rows.Count];
        var totals = new Dictionary<decimal, decimal>();
        int used = 0;
        decimal peak = 0, price = 0;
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
                peak = 0;
            }
            if (nextUnit) used++;

            // Positive volumes only increase. Updating the changed levels suffices.
            // Tied totals select the lower boundary regardless of enumeration order.
            foreach (var (level, volume) in row.Levels)
            {
                decimal amount = side switch
                {
                    TradeDirection.Buy => volume.Buy,
                    TradeDirection.Sell => volume.Sell,
                    _ => volume.Unknown
                };
                if (amount == 0) continue;
                totals.TryGetValue(level, out decimal old);
                decimal sum = old + amount;
                totals[level] = sum;
                if (sum > peak || (sum == peak && level < price))
                {
                    peak = sum;
                    price = level;
                }
            }
            // No matching lots means zero volume and no corresponding price.
            result[i] = output == Output.Lots ? (double)peak : peak == 0 ? double.NaN : (double)price;
        }
        return result;
    }
}
