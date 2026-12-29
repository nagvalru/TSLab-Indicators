using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Weighted Close", "Взвешенная цена закрытия")]
[HelperName("Weighted Close", Language = Constants.En)]
[HelperName("Взвешенная цена закрытия", Language = Constants.Ru)]
[BlockDescription(nameof(WeightedClose))]
[BlockHelperDescription(nameof(WeightedClose), Constants.Ru)]
[BlockHelperDescription(nameof(WeightedClose), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WeightedClose : IBar2DoubleHandler, IStreamHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        var output = new double[count];
        for (int i = 0; i < count; i++)
            output[i] = Price(high[i], low[i], close[i]);
        return output;
    }

    private static double Price(double high, double low, double close)
    {
        // Each bar is independent. A missing quote affects only this bar.
        if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close))
            return double.NaN;
        if (high == close && low == close) return close;

        // Fast path for ordinary exchange quotes. The bound keeps the sum
        // of four scaled integers below 2^53. Never round a quote to fit:
        // use this path only if every price round-trips exactly.
        const double scale = 100_000_000;
        if (Math.Abs(high) <= 10_000_000 && Math.Abs(low) <= 10_000_000 && Math.Abs(close) <= 10_000_000)
        {
            double h = Math.Round(high * scale);
            double l = Math.Round(low * scale);
            double c = Math.Round(close * scale);
            if (h / scale == high && l / scale == low && c / scale == close)
                return (h + l + 2 * c) / (4 * scale);
        }

        // The close has weight 1/2, each extreme has weight 1/4.
        // Equal decimal prices must not produce a spurious crossover.
        // Use decimal only when it preserves all three input quotes.
        if (CanConvert(high) && CanConvert(low) && CanConvert(close))
        {
            decimal h = (decimal)high, l = (decimal)low, c = (decimal)close;
            if ((double)h == high && (double)l == low && (double)c == close)
                return (double)((h + l + 2m * c) / 4m);
        }

        // Retain full double precision for other inputs. Halve the terms
        // before adding only if the sum would otherwise overflow.
        return Midpoint(Midpoint(high, low), close);
    }

    private static bool CanConvert(double x) =>
        x == 0 || Math.Abs(x) is >= 1e-12 and <= 1e28;

    private static double Midpoint(double a, double b)
    {
        double sum = a + b;
        return double.IsFinite(sum) ? sum * 0.5 : a * 0.5 + b * 0.5;
    }
}
