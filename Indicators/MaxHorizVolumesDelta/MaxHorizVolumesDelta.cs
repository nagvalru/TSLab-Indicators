using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Maximum Volume Cluster Delta", "Дельта кластера с максимальным объёмом")]
[HelperName("Maximum Volume Cluster Delta", Language = Constants.En)]
[HelperName("Дельта кластера с максимальным объёмом", Language = Constants.Ru)]
[BlockDescription(nameof(MaxHorizVolumesDelta))]
[BlockHelperDescription(nameof(MaxHorizVolumesDelta), Constants.Ru)]
[BlockHelperDescription(nameof(MaxHorizVolumesDelta), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxHorizVolumesDelta : IBar2DoubleHandler
{
    [HelperName("Cluster width", Constants.En)]
    [HelperName("Ширина кластера", Constants.Ru)]
    [BlockDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ClasterWidth))]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ClasterWidth), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ClasterWidth), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int ClasterWidth { get; set; } = 1;

    [HelperName("Reset period", Constants.En)]
    [HelperName("Период сброса", Constants.Ru)]
    [BlockDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ResetPeriod))]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ResetPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(ResetPeriod), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int ResetPeriod { get; set; } = 1;

    [HelperName("Count trades", Constants.En)]
    [HelperName("Считать сделки", Constants.Ru)]
    [BlockDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(UseTradesCount))]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(UseTradesCount), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxHorizVolumesDelta) + "." + nameof(UseTradesCount), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool UseTradesCount { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int width = ClasterWidth, period = ResetPeriod;
        bool count = UseTradesCount;
        if (width is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(ClasterWidth));
        if (period is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(ResetPeriod));

        var bars = source.Bars;
        var result = new double[bars.Count];
        if (result.Length == 0) return result;
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        decimal step = AsDecimal(tick), lot = AsDecimal(lotSize);
        if (step <= 0 || lot <= 0) throw new ArgumentOutOfRangeException(nameof(source));

        int first = 0;
        if (source.IntervalBase != DataIntervals.DAYS)
        {
            var start = TimeSpan.FromHours(10);
            while (first < result.Length && bars[first].Date.TimeOfDay != start) first++;
        }

        // Every cluster uses the same lot size. Rank by quantity and convert only
        // the winning delta to lots, without rounding each trade separately.
        var profile = new Dictionary<decimal, (decimal Volume, decimal Delta)>();
        decimal peak = 0, delta = 0;
        int days = 0;
        for (int i = first; i < result.Length; i++)
        {
            if (i == first || bars[i].Date.Date != bars[i - 1].Date.Date)
            {
                if (days == period) days = 0;
                if (days++ == 0)
                {
                    profile.Clear();
                    peak = delta = 0;
                }
            }

            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                decimal key = LowerTick(price, tick, step, width);
                profile.TryGetValue(key, out var row);
                decimal amount = AsDecimal(quantity);
                int sign = trade.Direction switch
                {
                    TradeDirection.Buy => 1,
                    TradeDirection.Sell => -1,
                    _ => 0
                };
                row.Volume += amount;
                row.Delta += sign * (count ? 1 : amount);
                profile[key] = row;

                // Strict comparison keeps the first cluster to reach a tied total.
                if (row.Volume <= peak) continue;
                peak = row.Volume;
                delta = row.Delta;
            }
            result[i] = (double)(count ? delta : delta / lot);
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
