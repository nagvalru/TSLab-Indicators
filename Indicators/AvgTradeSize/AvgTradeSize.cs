using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Cumulative Average Trade Size", "Средний размер сделки с начала расчёта")]
[HelperName("Cumulative Average Trade Size", Language = Constants.En)]
[HelperName("Средний размер сделки с начала расчёта", Language = Constants.Ru)]
[BlockDescription(nameof(AvgTradeSize))]
[BlockHelperDescription(nameof(AvgTradeSize), Constants.Ru)]
[BlockHelperDescription(nameof(AvgTradeSize), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AvgTradeSize : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        double lot = source.LotSize;
        if (!double.IsFinite(lot) || lot <= 0)
            throw new ArgumentOutOfRangeException(nameof(source), "Lot size must be positive.");

        // Accumulate volume and count over the same set of trades, across dates.
        // GetTrades may have data even when the provider leaves TicksCount at zero.
        var result = new double[bars.Count];
        long count = 0;
        double volume = 0, correction = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            if (bar.TicksCount > 0)
            {
                Add(bar.Volume);
                count += bar.TicksCount;
            }
            else
            {
                var trades = source.GetTrades(i);
                for (int j = 0; j < trades.Count; j++)
                    Add(trades[j].Quantity);
                count += trades.Count;
            }
            result[i] = count == 0 ? double.NaN : volume / lot / count;
        }
        return result;

        // Compensated summation preserves small fractional sizes on long histories.
        void Add(double quantity)
        {
            if (quantity < 0 || !double.IsFinite(quantity))
                throw new ArgumentException("Trade volume must be finite and nonnegative.", nameof(source));
            double adjusted = quantity - correction;
            double sum = volume + adjusted;
            if (!double.IsFinite(sum)) throw new OverflowException("Cumulative volume overflow.");
            correction = (sum - volume) - adjusted;
            volume = sum;
        }
    }
}
