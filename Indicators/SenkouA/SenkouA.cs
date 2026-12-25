using TSLab.Script;
using TSLab.Script.Helpers;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Senkou Span A", "Линия Сенкоу А")]
[HelperName("Senkou Span A", Language = Constants.En)]
[HelperName("Линия Сенкоу А", Language = Constants.Ru)]
[BlockDescription(nameof(SenkouA))]
[BlockHelperDescription(nameof(SenkouA), Constants.Ru)]
[BlockHelperDescription(nameof(SenkouA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SenkouA : IStreamHandler
{
    [HelperName("Tenkan period", Constants.En)]
    [HelperName("Период Тенкан", Constants.Ru)]
    [BlockDescription(nameof(SenkouA) + "." + nameof(TenkanPeriod))]
    [BlockHelperDescription(nameof(SenkouA) + "." + nameof(TenkanPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SenkouA) + "." + nameof(TenkanPeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "25", Step = "1", EditorMin = "1")]
    public int TenkanPeriod { get; set; } = 9;

    [HelperName("Kijun period", Constants.En)]
    [HelperName("Период Киджун", Constants.Ru)]
    [BlockDescription(nameof(SenkouA) + "." + nameof(KijunPeriod))]
    [BlockHelperDescription(nameof(SenkouA) + "." + nameof(KijunPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SenkouA) + "." + nameof(KijunPeriod), Constants.En)]
    [HandlerParameter(true, "26", Min = "5", Max = "52", Step = "1", EditorMin = "1")]
    public int KijunPeriod { get; set; } = 26;

    public IList<double> Execute(ISecurity source)
    {
        if (source == null)
            return Array.Empty<double>();
        int tenkan = TenkanPeriod;
        int kijun = KijunPeriod;
        if (tenkan < 1)
            throw new ArgumentOutOfRangeException(nameof(TenkanPeriod));
        if (kijun < 1)
            throw new ArgumentOutOfRangeException(nameof(KijunPeriod));

        var high = source.HighPrices;
        int count = high.Count;
        var result = new double[count];
        // Preserve the original warm-up: the first source index is kijun,
        // not kijun - 1. Subtract before comparing to avoid overflow.
        if (count - kijun <= kijun)
            return result;

        var highs = AsReadOnly(high);
        var lows = AsReadOnly(source.LowPrices);
        // Use the same extrema as the built-in blocks, including partial windows
        // when Tenkan is longer than the available history.
        var fastHigh = Series.Highest(highs, tenkan);
        var fastLow = Series.Lowest(lows, tenkan);
        var baseHigh = tenkan == kijun ? fastHigh : Series.Highest(highs, kijun);
        var baseLow = tenkan == kijun ? fastLow : Series.Lowest(lows, kijun);

        // A midpoint computed at t appears kijun bars to its right.
        // No samples are generated beyond the last bar of the instrument.
        for (int t = kijun; t < count - kijun; t++)
        {
            double conversion = 0.5 * (fastHigh[t] + fastLow[t]);
            double basis = 0.5 * (baseHigh[t] + baseLow[t]);
            result[t + kijun] = 0.5 * (conversion + basis);
        }
        return result;
    }

    private static IReadOnlyList<double> AsReadOnly(IList<double> prices) =>
        prices as IReadOnlyList<double> ?? prices.ToArray();
}
