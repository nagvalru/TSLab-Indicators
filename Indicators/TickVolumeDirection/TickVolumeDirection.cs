using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Directional Trade Volume", "Объём сделок по направлению")]
[HelperName("Directional Trade Volume", Language = Constants.En)]
[HelperName("Объём сделок по направлению", Language = Constants.Ru)]
[BlockDescription(nameof(TickVolumeDirection))]
[BlockHelperDescription(nameof(TickVolumeDirection), Constants.Ru)]
[BlockHelperDescription(nameof(TickVolumeDirection), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TickVolumeDirection : IBar2DoubleHandler
{
    [HelperName("Mode", Constants.En)]
    [HelperName("Режим", Constants.Ru)]
    [BlockDescription(nameof(TickVolumeDirection) + "." + nameof(Mode))]
    [BlockHelperDescription(nameof(TickVolumeDirection) + "." + nameof(Mode), Constants.Ru)]
    [BlockHelperDescription(nameof(TickVolumeDirection) + "." + nameof(Mode), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "5", Step = "1", EditorMin = "0", EditorMax = "5")]
    public int Mode { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (Mode is < 0 or > 5) Mode = 0;
        // Reported sides include the first trade and unchanged prices.
        if (Mode == 4) return new BuyVolumeDelta().Execute(source);
        if (Mode == 5) return new SellVolumeDelta().Execute(source);

        var result = new double[source.Bars.Count];
        var description = source.SecurityDescription;
        for (int i = 0; i < result.Length; ++i)
        {
            decimal up = 0, down = 0;
            var trades = source.GetTrades(i);
            for (int j = 1; j < trades.Count; ++j)
            {
                var trade = trades[j];
                double price = trade.Price, previous = trades[j - 1].Price;
                if (price == previous) continue;
                double quantity = trade.Quantity;
                if (!(quantity > 0) || !double.IsFinite(quantity)) continue;
                double lots = description?.RoundLots(quantity / source.LotSize) ?? quantity;
                if (!(lots > 0) || !double.IsFinite(lots)) continue;
                if (price > previous) up += AsDecimal(lots);
                else if (price < previous) down += AsDecimal(lots);
            }
            result[i] = Mode switch
            {
                1 when up == 0 || down == 0 => 0,
                1 => up >= down ? Ratio(up, down) : -Ratio(down, up),
                2 => Ratio(up, down),
                3 => Ratio(down, up),
                _ => (double)(up - down)
            };
        }
        return result;
    }

    private static double Ratio(decimal a, decimal b)
    {
        if (b == 0) return double.NaN;
        if (a == b) return 1;
        double ratio = (double)a / (double)b;
        return ratio != 1 ? ratio : a < b ? Math.BitDecrement(1d) : Math.BitIncrement(1d);
    }

    private static decimal AsDecimal(double quantity)
    {
        // Accumulate decimal trade sizes (0.1 + 0.2 == 0.3) without losing adjacent values.
        decimal compact = (decimal)quantity;
        return (double)compact == quantity
            ? compact
            : decimal.Parse(quantity.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
