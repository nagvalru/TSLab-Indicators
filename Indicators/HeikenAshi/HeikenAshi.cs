using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Heikin-Ashi Candles", "Свечи Хейкен Аши")]
[HelperName("Heikin-Ashi Candles", Language = Constants.En)]
[HelperName("Свечи Хейкен Аши", Language = Constants.Ru)]
[BlockDescription(nameof(HeikenAshi))]
[BlockHelperDescription(nameof(HeikenAshi), Constants.Ru)]
[BlockHelperDescription(nameof(HeikenAshi), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class HeikenAshi : IBar2BarHandler
{
    public ISecurity Execute(ISecurity source)
    {
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        double open = 0, close = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            // Only the seed uses raw endpoints. Continue from the previous synthetic body.
            open = i == 0 ? Midpoint(bar.Open, bar.Close) : Midpoint(open, close);
            close = Midpoint(Midpoint(bar.Open, bar.Close), Midpoint(bar.High, bar.Low));
            double high = Math.Max(bar.High, Math.Max(open, close));
            double low = Math.Min(bar.Low, Math.Min(open, close));

            result[i] = new DataBar(bar.Date, open, high, low, close,
                bar.Volume, bar.Interest, bar.FirstTradeId)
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
            // Some constructed inputs expose their bars but cannot clone the security.
            return SyntheticBars.Create(result, source);
        }
    }

    private static double Midpoint(double a, double b)
    {
        // Avoid overflow for large, same-sign finite prices.
        double sum = a + b;
        return double.IsInfinity(sum) ? a * 0.5 + b * 0.5 : sum * 0.5;
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source)
            => new Security(bars, $"{source.Symbol}.HeikenAshi", source);
    }
}
