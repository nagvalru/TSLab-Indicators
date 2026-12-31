using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Buy/Sell Volume Ratio", "Отношение объёма покупок к объёму продаж")]
[HelperName("Buy/Sell Volume Ratio", Language = Constants.En)]
[HelperName("Отношение объёма покупок к объёму продаж", Language = Constants.Ru)]
[BlockDescription(nameof(BuyVolumeDelta))]
[BlockHelperDescription(nameof(BuyVolumeDelta), Constants.Ru)]
[BlockHelperDescription(nameof(BuyVolumeDelta), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BuyVolumeDelta : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Bars.Count];
        for (int i = 0; i < result.Length; i++)
        {
            decimal buys = 0, sells = 0;
            var trades = source.GetTrades(i);
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                var side = trade.Direction;
                if (side is not (TradeDirection.Buy or TradeDirection.Sell)) continue;
                double quantity = trade.Quantity;
                if (!(quantity > 0) || !double.IsFinite(quantity)) continue;
                if (side == TradeDirection.Buy) buys += AsDecimal(quantity);
                else sells += AsDecimal(quantity);
            }

            // No sell volume means no ratio. Zero is reserved for sells without buys.
            if (sells == 0) result[i] = double.NaN;
            else if (buys == sells) result[i] = 1;
            else
            {
                // A rounded quotient must not indicate equal volume for unequal totals.
                double ratio = (double)buys / (double)sells;
                result[i] = ratio != 1 ? ratio :
                    buys < sells ? Math.BitDecrement(1d) : Math.BitIncrement(1d);
            }
        }
        return result;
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
