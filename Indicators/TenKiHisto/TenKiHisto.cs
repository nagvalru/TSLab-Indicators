using TSLab.Script;
using TSLab.Script.Helpers;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Tenkan–Kijun Difference", "Разность Тенкан и Киджун")]
[HelperName("Tenkan–Kijun Difference", Language = Constants.En)]
[HelperName("Разность Тенкан и Киджун", Language = Constants.Ru)]
[BlockDescription(nameof(TenKiHisto))]
[BlockHelperDescription(nameof(TenKiHisto), Constants.Ru)]
[BlockHelperDescription(nameof(TenKiHisto), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TenKiHisto : IStreamHandler
{
    [HelperName("Tenkan period", Constants.En)]
    [HelperName("Период Тенкан", Constants.Ru)]
    [BlockDescription(nameof(TenKiHisto) + "." + nameof(Tenkan))]
    [BlockHelperDescription(nameof(TenKiHisto) + "." + nameof(Tenkan), Constants.Ru)]
    [BlockHelperDescription(nameof(TenKiHisto) + "." + nameof(Tenkan), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "15", Step = "1", EditorMin = "1")]
    public int Tenkan { get; set; } = 10;

    [HelperName("Kijun period", Constants.En)]
    [HelperName("Период Киджун", Constants.Ru)]
    [BlockDescription(nameof(TenKiHisto) + "." + nameof(Kijun))]
    [BlockHelperDescription(nameof(TenKiHisto) + "." + nameof(Kijun), Constants.Ru)]
    [BlockHelperDescription(nameof(TenKiHisto) + "." + nameof(Kijun), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "50", Step = "1", EditorMin = "1")]
    public int Kijun { get; set; } = 20;

    public IList<double> Execute(ISecurity source)
    {
        if (source == null)
            return Array.Empty<double>();
        int tenkan = Tenkan, kijun = Kijun;
        if (tenkan < 1)
            throw new ArgumentOutOfRangeException(nameof(Tenkan));
        if (kijun < 1)
            throw new ArgumentOutOfRangeException(nameof(Kijun));

        var highs = AsReadOnly(source.HighPrices);
        if (highs.Count == 0)
            return Array.Empty<double>();
        var lows = AsReadOnly(source.LowPrices);
        // Both extrema include the current bar. Partial windows at the start
        // use the same bars until the shorter period is exceeded.
        var th = Series.Highest(highs, tenkan);
        var tl = Series.Lowest(lows, tenkan);
        var kh = tenkan == kijun ? th : Series.Highest(highs, kijun);
        var kl = tenkan == kijun ? tl : Series.Lowest(lows, kijun);

        // Preserve the order of the two midpoints even for reversed periods.
        // No shift and no intermediate arrays for the two lines.
        var result = new double[highs.Count];
        for (int i = 0; i < result.Length; ++i)
            result[i] = 0.5 * (th[i] + tl[i]) - 0.5 * (kh[i] + kl[i]);
        return result;
    }

    private static IReadOnlyList<double> AsReadOnly(IList<double> prices) =>
        prices as IReadOnlyList<double> ?? prices.ToArray();
}
