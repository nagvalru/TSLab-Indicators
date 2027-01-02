using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Average Cluster Volume", "Средний объём кластера")]
[HelperName("Average Cluster Volume", Language = Constants.En)]
[HelperName("Средний объём кластера", Language = Constants.Ru)]
[BlockDescription(nameof(AvgClasterVolume))]
[BlockHelperDescription(nameof(AvgClasterVolume), Constants.Ru)]
[BlockHelperDescription(nameof(AvgClasterVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "MinLots")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AvgClasterVolume : IStreamHandler
{
    [HelperName("Initial volume in lots", Constants.En)]
    [HelperName("Начальный объём в лотах", Constants.Ru)]
    [BlockDescription(nameof(AvgClasterVolume) + "." + nameof(InitAvgVolume))]
    [BlockHelperDescription(nameof(AvgClasterVolume) + "." + nameof(InitAvgVolume), Constants.Ru)]
    [BlockHelperDescription(nameof(AvgClasterVolume) + "." + nameof(InitAvgVolume), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "100000", Step = "100", EditorMin = "0", EditorMax = "100000", NotOptimized = true)]
    public double InitAvgVolume { get; set; }

    [HelperName("Initial cluster count", Constants.En)]
    [HelperName("Начальное число кластеров", Constants.Ru)]
    [BlockDescription(nameof(AvgClasterVolume) + "." + nameof(InitClasterCnt))]
    [BlockHelperDescription(nameof(AvgClasterVolume) + "." + nameof(InitClasterCnt), Constants.Ru)]
    [BlockHelperDescription(nameof(AvgClasterVolume) + "." + nameof(InitClasterCnt), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "100000", Step = "100", EditorMin = "0", EditorMax = "100000", NotOptimized = true)]
    public int InitClasterCnt { get; set; }

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> minimumLots)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(minimumLots);
        double initial = InitAvgVolume;
        long count = InitClasterCnt;
        if (!double.IsFinite(initial) || initial is < 0 or > 100000)
            throw new ArgumentOutOfRangeException(nameof(InitAvgVolume));
        if (count is < 0 or > 100000)
            throw new ArgumentOutOfRangeException(nameof(InitClasterCnt));

        var result = new double[source.Bars.Count];
        if (result.Length == 0) return result;
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        double width = widths.Count == 0 ? 1 : widths[0];
        double minimum = minimumLots.Count == 0 ? 1 : minimumLots[0];
        if (!double.IsFinite(width) || !double.IsFinite(minimum))
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        decimal size = AsDecimal(Math.Max(1, width)) * AsDecimal(tick);
        decimal lot = AsDecimal(lotSize);
        // Keep the numerator and threshold in instrument units until division.
        // InitAvgVolume is the sum of the initial volumes, despite its name.
        decimal threshold = AsDecimal(Math.Max(0, minimum)) * lot;
        decimal total = AsDecimal(initial) * lot;
        var volumes = new Dictionary<decimal, decimal>();
        for (int i = 0; i < result.Length; i++)
        {
            volumes.Clear();
            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                decimal key = decimal.Floor(AsDecimal(price) / size);
                volumes.TryGetValue(key, out decimal amount);
                volumes[key] = amount + AsDecimal(quantity);
            }
            foreach (decimal amount in volumes.Values)
            {
                if (amount < threshold) continue;
                total += amount;
                count++;
            }
            result[i] = count == 0 ? 0 : (double)(total / (lot * count));
        }
        return result;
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
