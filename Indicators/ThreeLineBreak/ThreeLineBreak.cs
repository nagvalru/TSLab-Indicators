using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Range Breakout Candles", "Свечи по пробою диапазона")]
[HelperName("Range Breakout Candles", Language = Constants.En)]
[HelperName("Свечи по пробою диапазона", Language = Constants.Ru)]
[BlockDescription(nameof(ThreeLineBreak))]
[BlockHelperDescription(nameof(ThreeLineBreak), Constants.Ru)]
[BlockHelperDescription(nameof(ThreeLineBreak), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class ThreeLineBreak : IBar2BarHandler
{
    [HelperName("Number of bars", Constants.En)]
    [HelperName("Число свечей", Constants.Ru)]
    [BlockDescription(nameof(ThreeLineBreak) + "." + nameof(LinesBreak))]
    [BlockHelperDescription(nameof(ThreeLineBreak) + "." + nameof(LinesBreak), Constants.Ru)]
    [BlockHelperDescription(nameof(ThreeLineBreak) + "." + nameof(LinesBreak), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "6", Step = "1", EditorMin = "3", EditorMax = "6")]
    public int LinesBreak { get; set; } = 3;

    public ISecurity Execute(ISecurity source)
    {
        int n = LinesBreak;
        if (n is < 3 or > 6) throw new ArgumentOutOfRangeException(nameof(LinesBreak));
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        bool up = true;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            if (i >= n)
            {
                // Use the previous N original bars. Today's wick cannot move its own threshold.
                double high = bars[i - n].High, low = bars[i - n].Low;
                for (int j = i - n + 1; j < i; ++j)
                {
                    var previous = bars[j];
                    high = Math.Max(high, previous.High);
                    low = Math.Min(low, previous.Low);
                }
                if (bar.Close > high) up = true;
                else if (bar.Close < low) up = false;
                // Keep the state even when the previous candle had no body.
            }

            double open = up ? bar.Low : bar.High;
            double close = up ? bar.High : bar.Low;
            DataBar candle = bar is BidAskBar quotes
                ? new BidAskBar(bar.Date, open, bar.High, bar.Low, close,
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
                : new DataBar(bar.Date, open, bar.High, bar.Low, close,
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

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source)
            => new Security(bars, $"{source.Symbol}.ThreeLineBreak", source);
    }
}
