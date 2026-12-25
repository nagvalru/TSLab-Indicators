using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Chikou Span", "Линия Чикоу")]
[HelperName("Chikou Span", Language = Constants.En)]
[HelperName("Линия Чикоу", Language = Constants.Ru)]
[BlockDescription(nameof(Chinkou))]
[BlockHelperDescription(nameof(Chinkou), Constants.Ru)]
[BlockHelperDescription(nameof(Chinkou), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Chinkou : IStreamHandler
{
    [HelperName("Shift in bars", Constants.En)]
    [HelperName("Сдвиг в барах", Constants.Ru)]
    [BlockDescription(nameof(Chinkou) + "." + nameof(KijunPeriod))]
    [BlockHelperDescription(nameof(Chinkou) + "." + nameof(KijunPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(Chinkou) + "." + nameof(KijunPeriod), Constants.En)]
    [HandlerParameter(true, "26", Min = "5", Max = "52", Step = "1", EditorMin = "1")]
    public int KijunPeriod { get; set; } = 26;

    // The value plotted at i comes from i + shift. It is not available at i.
    // A stream recalculation can backfill the old tail, including on closed bars.
    public IList<double> Execute(ISecurity source)
    {
        var close = source?.ClosePrices;
        if (close == null || close.Count == 0)
            return Array.Empty<double>();

        int shift = KijunPeriod;
        if (shift < 1)
            throw new ArgumentOutOfRangeException(nameof(KijunPeriod));

        // Keep the original zero padding, even when the entire history is shorter
        // than the shift. Preserve missing prices and the order of the input bars.
        var result = new double[close.Count];
        int available = result.Length - shift;
        if (available > 0)
        {
            if (close is double[] prices)
                Array.Copy(prices, shift, result, 0, available);
            else
                for (int i = 0; i < available; i++)
                    result[i] = close[i + shift];
        }
        return result;
    }
}
