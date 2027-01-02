using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Cluster Count", "Число кластеров")]
[HelperName("Cluster Count", Language = Constants.En)]
[HelperName("Число кластеров", Language = Constants.Ru)]
[BlockDescription(nameof(ClastersCount))]
[BlockHelperDescription(nameof(ClastersCount), Constants.Ru)]
[BlockHelperDescription(nameof(ClastersCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "MinLots")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ClastersCount : IStreamHandler
{
    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> minimumLots)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(minimumLots);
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
        if (size <= 0 || lot <= 0) throw new ArgumentOutOfRangeException(nameof(source));
        // Compare in instrument units. A cluster exactly at the minimum counts.
        decimal threshold = AsDecimal(Math.Max(0, minimum)) * lot;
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
                decimal value = AsDecimal(price);
                decimal remainder = value % size;
                decimal key = value - remainder - (remainder < 0 ? size : 0);
                volumes.TryGetValue(key, out decimal amount);
                volumes[key] = amount + AsDecimal(quantity);
            }
            int count = 0;
            foreach (decimal amount in volumes.Values)
                if (amount >= threshold) count++;
            result[i] = count;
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
