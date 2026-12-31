using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Volume Threshold Price", "Цена кластера с заданным объёмом")]
[HelperName("Volume Threshold Price", Language = Constants.En)]
[HelperName("Цена кластера с заданным объёмом", Language = Constants.Ru)]
[BlockDescription(nameof(HorizVolumes))]
[BlockHelperDescription(nameof(HorizVolumes), Constants.Ru)]
[BlockHelperDescription(nameof(HorizVolumes), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class HorizVolumes : IBar2DoubleHandler
{
    [HelperName("Ticks per cluster", Constants.En)]
    [HelperName("Шагов в кластере", Constants.Ru)]
    [BlockDescription(nameof(HorizVolumes) + "." + nameof(ClasterWidth))]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(ClasterWidth), Constants.Ru)]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(ClasterWidth), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int ClasterWidth { get; set; } = 5;

    [HelperName("Threshold in lots", Constants.En)]
    [HelperName("Порог в лотах", Constants.Ru)]
    [BlockDescription(nameof(HorizVolumes) + "." + nameof(LotCount))]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(LotCount), Constants.Ru)]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(LotCount), Constants.En)]
    [HandlerParameter(true, "5000", Min = "100", Max = "100000", Step = "100", EditorMin = "100", EditorMax = "100000")]
    public int LotCount { get; set; } = 5000;

    [HelperName("Reset period", Constants.En)]
    [HelperName("Период сброса", Constants.Ru)]
    [BlockDescription(nameof(HorizVolumes) + "." + nameof(ResetPeriod))]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(ResetPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(ResetPeriod), Constants.En)]
    [HandlerParameter(true, "6", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int ResetPeriod { get; set; } = 6;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(HorizVolumes) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(HorizVolumes) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool UseDayNotBars { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int width = ClasterWidth, lots = LotCount, period = ResetPeriod;
        bool days = UseDayNotBars;
        if (width is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(ClasterWidth));
        if (lots is < 100 or > 100000) throw new ArgumentOutOfRangeException(nameof(LotCount));
        if (period is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(ResetPeriod));

        var bars = source.Bars;
        var result = new double[bars.Count];
        if (result.Length == 0) return result;
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));

        // Compare quantities in the instrument's units to avoid rounding each trade to lots.
        decimal threshold = lots * AsDecimal(lotSize);
        decimal step = AsDecimal(tick);
        var volume = new Dictionary<long, decimal>();
        int first = 0;
        if (source.IntervalBase != DataIntervals.DAYS)
        {
            var start = TimeSpan.FromHours(10);
            while (first < result.Length && bars[first].Date.TimeOfDay != start) first++;
        }

        double level = 0;
        int elapsed = 0;
        for (int i = first; i < result.Length; i++)
        {
            // Count consecutive bars across midnight, or distinct dates that contain bars.
            if (i > first && (!days || bars[i].Date.Date != bars[i - 1].Date.Date))
            {
                if (++elapsed == period)
                {
                    volume.Clear();
                    elapsed = 0;
                    level = 0;
                }
            }

            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                long key = LowerTick(price, tick, step, width);
                volume.TryGetValue(key, out decimal amount);
                if (amount < threshold)
                {
                    amount += AsDecimal(quantity);
                    volume[key] = amount;
                }
                // A later trade in a qualifying cluster selects it again.
                if (amount >= threshold) level = (double)(key * step);
            }
            result[i] = level;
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
