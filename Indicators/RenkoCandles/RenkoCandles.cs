using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Renko Candles", "Свечи Ренко")]
[HelperName("Renko Candles", Language = Constants.En)]
[HelperName("Свечи Ренко", Language = Constants.Ru)]
[BlockDescription(nameof(RenkoCandles))]
[BlockHelperDescription(nameof(RenkoCandles), Constants.Ru)]
[BlockHelperDescription(nameof(RenkoCandles), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class RenkoCandles : IBar2BarHandler
{
    [HelperName("Brick size", Constants.En)]
    [HelperName("Размер блока", Constants.Ru)]
    [BlockDescription(nameof(RenkoCandles) + "." + nameof(Range))]
    [BlockHelperDescription(nameof(RenkoCandles) + "." + nameof(Range), Constants.Ru)]
    [BlockHelperDescription(nameof(RenkoCandles) + "." + nameof(Range), Constants.En)]
    [HandlerParameter(true, "500", Min = "1", Max = "10000", Step = "500", EditorMin = "1", EditorMax = "10000")]
    public double Range { get; set; } = 500;

    public ISecurity Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!double.IsFinite(Range) || Range is < 1 or > 10000)
            throw new ArgumentOutOfRangeException(nameof(Range));

        decimal step = GridValue(Range);
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        decimal bottom = 0, top = 0;
        double low = double.NaN, high = double.NaN;
        bool up = true;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            if (double.IsFinite(bar.Close))
            {
                decimal price = GridValue(bar.Close);
                // The seed contains the first close. Later bars show only
                // the last completed brick, even when the close gaps.
                if (double.IsNaN(low))
                {
                    bottom = FloorToGrid(price, step);
                    top = bottom + step;
                }
                else if (price >= top + step)
                {
                    top = FloorToGrid(price, step);
                    bottom = top - step;
                    up = true;
                }
                else if (price <= bottom - step)
                {
                    bottom = -FloorToGrid(-price, step);
                    top = bottom + step;
                    up = false;
                }
                low = (double)bottom;
                high = (double)top;
            }

            double open = up ? low : high;
            double close = up ? high : low;
            DataBar candle = bar is BidAskBar quotes
                ? new BidAskBar(bar.Date, open, high, low, close,
                    bar.Volume, bar.Interest, bar.FirstTradeId)
                {
                    Bid = quotes.Bid,
                    Ask = quotes.Ask,
                    BidQty = quotes.BidQty,
                    AskQty = quotes.AskQty,
                    BuyCount = quotes.BuyCount,
                    SellCount = quotes.SellCount,
                    StepPrice = quotes.StepPrice,
                    Volatility = quotes.Volatility,
                    TheoreticalPrice = quotes.TheoreticalPrice
                }
                : new DataBar(bar.Date, open, high, low, close,
                    bar.Volume, bar.Interest, bar.FirstTradeId);
            candle.OriginalFirstIndex = bar.OriginalFirstIndex;
            candle.OriginalLastIndex = bar.OriginalLastIndex;
            candle.IsAdditional = bar.IsAdditional;
            candle.IsReadonly = bar.IsReadonly;
            result[i] = candle;
        }
        try
        {
            return source.CloneAndReplaceBars(result);
        }
        catch (NotSupportedException)
        {
            // Some constructed inputs expose their bars but cannot clone the security.
            return SyntheticBars.Create(result, source);
        }
    }

    private static decimal FloorToGrid(decimal value, decimal step)
    {
        decimal remainder = value % step;
        return value - remainder - (remainder < 0 ? step : 0);
    }

    private static decimal GridValue(double value)
    {
        // Keep decimal price boundaries exact without turning the next
        // representable double on either side into a touch.
        if (value == Math.Truncate(value)) return (decimal)value;
        if (Math.Abs(value) < 1e-28) return Math.Sign(value) * 1e-28m;
        return decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source)
            => new Security(bars, $"{source.Symbol}.RenkoCandles", source);
    }
}
