using TSLab.Script;
using TSLab.Script.Helpers;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Senkou Span B", "Линия Сенкоу Б")]
[HelperName("Senkou Span B", Language = Constants.En)]
[HelperName("Линия Сенкоу Б", Language = Constants.Ru)]
[BlockDescription(nameof(SenkouB))]
[BlockHelperDescription(nameof(SenkouB), Constants.Ru)]
[BlockHelperDescription(nameof(SenkouB), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SenkouB : IStreamHandler
{
    [HelperName("Kijun period", Constants.En)]
    [HelperName("Период Киджун", Constants.Ru)]
    [BlockDescription(nameof(SenkouB) + "." + nameof(KijunPeriod))]
    [BlockHelperDescription(nameof(SenkouB) + "." + nameof(KijunPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SenkouB) + "." + nameof(KijunPeriod), Constants.En)]
    [HandlerParameter(true, "26", Min = "5", Max = "52", Step = "1", EditorMin = "1")]
    public int KijunPeriod { get; set; } = 26;

    [HelperName("Senkou Span B period", Constants.En)]
    [HelperName("Период Сенкоу Б", Constants.Ru)]
    [BlockDescription(nameof(SenkouB) + "." + nameof(MaxPeriod))]
    [BlockHelperDescription(nameof(SenkouB) + "." + nameof(MaxPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SenkouB) + "." + nameof(MaxPeriod), Constants.En)]
    [HandlerParameter(true, "52", Min = "25", Max = "255", Step = "1", EditorMin = "1")]
    public int MaxPeriod { get; set; } = 52;

    public IList<double> Execute(ISecurity source)
    {
        if (source == null)
            return Array.Empty<double>();
        int length = MaxPeriod;
        int shift = KijunPeriod;
        if (length < 1)
            throw new ArgumentOutOfRangeException(nameof(MaxPeriod));
        if (shift < 1)
            throw new ArgumentOutOfRangeException(nameof(KijunPeriod));

        var high = source.HighPrices;
        int count = high.Count;
        var result = new double[count];
        // The original leaves the first complete window blank. The first
        // displayed midpoint uses bars 2 through length + 1 (one-based).
        int end = count - shift;
        if (end <= length)
            return result;

        var highest = Series.Highest(AsReadOnly(high), length);
        var lowest = Series.Lowest(AsReadOnly(source.LowPrices), length);
        for (int i = length; i < end; i++)
            result[i + shift] = (highest[i] + lowest[i]) * 0.5;
        return result;
    }

    private static IReadOnlyList<double> AsReadOnly(IList<double> prices) =>
        prices as IReadOnlyList<double> ?? prices.ToArray();
}
