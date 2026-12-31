using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Open Interest Candles", "Свечи открытого интереса")]
[HelperName("Open Interest Candles", Language = Constants.En)]
[HelperName("Свечи открытого интереса", Language = Constants.Ru)]
[BlockDescription(nameof(CandleOi))]
[BlockHelperDescription(nameof(CandleOi), Constants.Ru)]
[BlockHelperDescription(nameof(CandleOi), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class CandleOi : IBar2BarHandler
{
    [HelperName("Full calculation", Constants.En)]
    [HelperName("Полный расчет", Constants.Ru)]
    [BlockDescription(nameof(CandleOi) + "." + nameof(CalcFullCandle))]
    [BlockHelperDescription(nameof(CandleOi) + "." + nameof(CalcFullCandle), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleOi) + "." + nameof(CalcFullCandle), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool CalcFullCandle { get; set; }

    public ISecurity Execute(ISecurity source)
    {
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double close = bar.Interest;
            // No earlier observation exists on the first bar. Never seed it from the next one.
            double open = i == 0 ? close : bars[i - 1].Interest;
            double high = Math.Max(open, close);
            double low = Math.Min(open, close);

            // Zero is a reported value. Only a missing or empty list calls for bar data.
            if (CalcFullCandle && Trades(source, i) is { Count: > 0 } trades)
            {
                open = high = low = close = trades[0].OpenInterest;
                for (int j = 1; j < trades.Count; ++j)
                {
                    close = trades[j].OpenInterest;
                    high = Math.Max(high, close);
                    low = Math.Min(low, close);
                }
            }

            result[i] = new DataBar(bar.Date, open, high, low, close,
                Math.Abs(close - open), close, bar.FirstTradeId)
            {
                OriginalFirstIndex = bar.OriginalFirstIndex,
                OriginalLastIndex = bar.OriginalLastIndex,
                IsAdditional = bar.IsAdditional,
                IsReadonly = bar.IsReadonly
            };
        }
        try
        {
            return source.CloneAndReplaceBars(result);
        }
        catch (NotSupportedException)
        {
            return SyntheticBars.Create(result, source, CalcFullCandle);
        }
    }

    private static IReadOnlyList<ITrade>? Trades(ISecurity source, int index)
    {
        try
        {
            return source.GetTrades(index);
        }
        catch (NotSupportedException)
        {
            // Some constructed securities have bars but no trade history.
            return null;
        }
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source, bool full)
            => new Security(bars, $"{source.Symbol}.CandleOi({full})", source);
    }
}
