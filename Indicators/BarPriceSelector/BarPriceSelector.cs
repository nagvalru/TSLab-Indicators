using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Bar Price Selector", "Выбор цены свечи")]
[HelperName("Bar Price Selector", Language = Constants.En)]
[HelperName("Выбор цены свечи", Language = Constants.Ru)]
[BlockDescription(nameof(BarPriceSelector))]
[BlockHelperDescription(nameof(BarPriceSelector), Constants.Ru)]
[BlockHelperDescription(nameof(BarPriceSelector), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarPriceSelector : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Price type", Constants.En)]
    [HelperName("Вид цены", Constants.Ru)]
    [BlockDescription(nameof(BarPriceSelector) + "." + nameof(Price))]
    [BlockHelperDescription(nameof(BarPriceSelector) + "." + nameof(Price), Constants.Ru)]
    [BlockHelperDescription(nameof(BarPriceSelector) + "." + nameof(Price), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "6", Step = "1", EditorMin = "0", EditorMax = "6", NotOptimized = true)]
    public int Price { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Price switch
        {
            0 => source.ClosePrices,
            1 => source.OpenPrices,
            2 => source.LowPrices,
            3 => source.HighPrices,
            4 => Average(source, false),
            5 => Average(source, true),
            6 => new WeightedClose().Execute(source),
            _ => throw new ArgumentOutOfRangeException(nameof(Price))
        };
    }

    private static double[] Average(ISecurity source, bool typical)
    {
        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = typical ? source.ClosePrices : null;
        var result = new double[source.Bars.Count];
        for (int i = 0; i < result.Length; ++i)
        {
            double h = high[i], l = low[i], c = close?[i] ?? 0;
            if (!double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                result[i] = double.NaN;
                continue;
            }
            if (h == l && (!typical || h == c))
            {
                result[i] = h;
                continue;
            }

            // Preserve decimal quotes on the exchange tick grid, without rounding
            // prices that do not round-trip. Three scaled integers fit in 53 bits.
            const double scale = 100_000_000;
            int divisor = typical ? 3 : 2;
            if (Math.Abs(h) <= 10_000_000 && Math.Abs(l) <= 10_000_000 && Math.Abs(c) <= 10_000_000)
            {
                double x = Math.Round(h * scale), y = Math.Round(l * scale), z = Math.Round(c * scale);
                if (x / scale == h && y / scale == l && z / scale == c)
                {
                    result[i] = (x + y + z) / (divisor * scale);
                    continue;
                }
            }

            // The mean may be finite even when the sum overflows.
            double sum = h + l + c;
            result[i] = double.IsFinite(sum)
                ? sum / divisor
                : (h * 0.25 + l * 0.25 + c * 0.25) / (divisor * 0.25);
        }
        return result;
    }
}
