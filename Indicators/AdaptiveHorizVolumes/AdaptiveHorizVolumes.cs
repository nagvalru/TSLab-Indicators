using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Variable Volume Threshold Price", "Цена кластера с переменным порогом объёма")]
[HelperName("Variable Volume Threshold Price", Language = Constants.En)]
[HelperName("Цена кластера с переменным порогом объёма", Language = Constants.Ru)]
[BlockDescription(nameof(AdaptiveHorizVolumes))]
[BlockHelperDescription(nameof(AdaptiveHorizVolumes), Constants.Ru)]
[BlockHelperDescription(nameof(AdaptiveHorizVolumes), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "Threshold")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdaptiveHorizVolumes : IStreamHandler
{
    [HelperName("Reset period", Constants.En)]
    [HelperName("Период сброса", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(ResetPeriod))]
    [BlockHelperDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(ResetPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(ResetPeriod), Constants.En)]
    [HandlerParameter(true, "6", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int ResetPeriod { get; set; } = 6;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveHorizVolumes) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool UseDayNotBars { get; set; }

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> thresholds)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(thresholds);
        int period = ResetPeriod;
        bool days = UseDayNotBars;
        if (period is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(ResetPeriod));
        double firstWidth = widths.Count == 0 ? 1 : widths[0];
        if (firstWidth is < 1 or > int.MaxValue || firstWidth != Math.Truncate(firstWidth))
            throw new ArgumentOutOfRangeException(nameof(widths), "The cluster width must be a positive whole number of ticks.");
        int width = (int)firstWidth;
        var bars = source.Bars;
        var result = new double[bars.Count];
        if (result.Length == 0) return result;
        if (thresholds.Count < bars.Count)
            throw new ArgumentException("Supply a threshold for each bar.", nameof(thresholds));
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        decimal step = AsDecimal(tick), lot = AsDecimal(lotSize);
        var volume = new SortedDictionary<long, decimal>();
        var lastIds = new Dictionary<long, long>();
        int first = 0;
        if (source.IntervalBase != DataIntervals.DAYS)
        {
            var start = TimeSpan.FromHours(10);
            while (first < result.Length && bars[first].Date.TimeOfDay != start) first++;
        }

        decimal peak = 0;
        int elapsed = 0;
        for (int i = first; i < result.Length; i++)
        {
            if (i > first && (!days || bars[i].Date.Date != bars[i - 1].Date.Date))
            {
                if (++elapsed == period)
                {
                    volume.Clear();
                    elapsed = 0;
                    peak = 0;
                }
            }

            lastIds.Clear();
            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                long key = LowerTick(price, tick, step, width);
                volume.TryGetValue(key, out decimal amount);
                // Keep all volume, even after crossing. A later threshold may be higher.
                volume[key] = amount += AsDecimal(quantity);
                peak = Math.Max(peak, amount);
                // Number is zero for text IDs. Never use a hash to order trades.
                lastIds[key] = trade.TradeNo.Number;
            }

            double lots = thresholds[i];
            if (volume.Count == 0 || !double.IsFinite(lots)) continue;
            decimal threshold;
            try { threshold = lots <= 0 ? 0 : AsDecimal(lots) * lot; }
            catch (OverflowException) { continue; } // Beyond any representable total.
            if (peak < threshold) continue;

            long selected = 0, highest = 0;
            foreach (var (key, id) in lastIds)
            {
                if (id <= 0 || id < highest || (id == highest && key >= selected)) continue;
                if (volume[key] < threshold) continue;
                selected = key;
                highest = id;
            }
            // Even a cluster with no new trades can qualify when the threshold drops.
            if (highest == 0)
            {
                foreach (var (key, amount) in volume)
                {
                    if (amount < threshold) continue;
                    selected = key;
                    break;
                }
            }
            result[i] = (double)(selected * step);
        }
        return result;
    }

    private static long LowerTick(double price, double tick, decimal step, int width)
    {
        // Division alone can yield 2.9999999999999996 for 0.3 / 0.1.
        // Compare with the actual tick price, keeping the neighbouring prices distinct.
        long index = checked((long)Math.Round(price / tick));
        if (price < (double)(index * step)) --index;
        long remainder = index % width;
        return checked(index - (remainder < 0 ? remainder + width : remainder));
    }

    private static decimal AsDecimal(double value)
    {
        decimal compact = (decimal)value;
        return (double)compact == value
            ? compact
            : decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
