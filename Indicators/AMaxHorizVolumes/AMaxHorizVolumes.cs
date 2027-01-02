using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Maximum Volume Cluster Price", "Цена кластера с максимальным объёмом")]
[HelperName("Maximum Volume Cluster Price", Language = Constants.En)]
[HelperName("Цена кластера с максимальным объёмом", Language = Constants.Ru)]
[BlockDescription(nameof(AMaxHorizVolumes))]
[BlockHelperDescription(nameof(AMaxHorizVolumes), Constants.Ru)]
[BlockHelperDescription(nameof(AMaxHorizVolumes), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMaxHorizVolumes : IStreamHandler
{
    [HelperName("Reset period", Constants.En)]
    [HelperName("Период сброса", Constants.Ru)]
    [BlockDescription(nameof(AMaxHorizVolumes) + "." + nameof(ResetPeriod))]
    [BlockHelperDescription(nameof(AMaxHorizVolumes) + "." + nameof(ResetPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AMaxHorizVolumes) + "." + nameof(ResetPeriod), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int ResetPeriod { get; set; } = 1;

    public IList<double> Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        int period = ResetPeriod;
        if (period is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(ResetPeriod));

        var bars = source.Bars;
        var result = new double[bars.Count];
        if (result.Length == 0) return result;
        if (widths.Count < result.Length)
            throw new ArgumentException("Supply a cluster width for each bar.", nameof(widths));
        double tick = source.Tick;
        if (!(tick > 0) || !double.IsFinite(tick))
            throw new ArgumentException("A positive tick size is required.", nameof(source));
        decimal step = AsDecimal(tick);
        int first = 0;
        if (source.IntervalBase != DataIntervals.DAYS)
        {
            var start = TimeSpan.FromHours(10);
            while (first < result.Length && bars[first].Date.TimeOfDay != start) first++;
        }

        // All trades belong to one instrument. Comparing quantities gives the same
        // ranking as comparing lots, without rounding each trade separately.
        var volume = new Dictionary<decimal, decimal>();
        decimal width = 0, peak = 0;
        double level = 0;
        int days = 0;
        for (int i = first; i < result.Length; i++)
        {
            if (i == first || bars[i].Date.Date != bars[i - 1].Date.Date)
            {
                if (days == period) days = 0;
                if (days++ == 0)
                {
                    volume.Clear();
                    peak = 0;
                    level = 0;
                    double input = widths[i];
                    width = double.IsFinite(input) ? AsDecimal(Math.Max(1, input)) : 0;
                }
            }

            if (width == 0)
            {
                result[i] = double.NaN;
                continue;
            }

            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                decimal key = LowerTick(price, tick, step, width);
                volume.TryGetValue(key, out decimal amount);
                amount += AsDecimal(quantity);
                volume[key] = amount;
                // Keep the first cluster to reach the maximum, including intra-bar ties.
                if (amount <= peak) continue;
                peak = amount;
                level = (double)(key * step);
            }
            result[i] = level;
        }
        return result;
    }

    private static decimal LowerTick(double price, double tick, decimal step, decimal width)
    {
        // Correct a rounded price/tick quotient without merging adjacent prices.
        long index = checked((long)Math.Round(price / tick));
        if (price < (double)(index * step)) --index;
        decimal remainder = index % width;
        return index - (remainder < 0 ? remainder + width : remainder);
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
