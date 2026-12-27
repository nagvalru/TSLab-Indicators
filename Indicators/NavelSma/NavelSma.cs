using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("SMA of Weighted Bar Prices", "SMA взвешенной цены свечи")]
[HelperName("SMA of Weighted Bar Prices", Language = Constants.En)]
[HelperName("SMA взвешенной цены свечи", Language = Constants.Ru)]
[BlockDescription(nameof(NavelSma))]
[BlockHelperDescription(nameof(NavelSma), Constants.Ru)]
[BlockHelperDescription(nameof(NavelSma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NavelSma : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(NavelSma) + "." + nameof(SmaPeriod))]
    [BlockHelperDescription(nameof(NavelSma) + "." + nameof(SmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(NavelSma) + "." + nameof(SmaPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "60", Step = "1", EditorMin = "1", EditorMax = "60", Name = "SmaPeriod", NotOptimized = false)]
    public int SmaPeriod { get; set; } = 20;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();
        var output = new double[count];
        var open = source.OpenPrices;
        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        int period = Math.Clamp(SmaPeriod, 1, 60);
        Span<double> window = stackalloc double[period];
        int missingUntil = 0;
        for (int i = 0; i < count; i++)
        {
            double o = open[i], h = high[i], l = low[i], c = close[i];
            if (!double.IsFinite(o) || !double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                // A missing price invalidates exactly the windows containing this bar.
                missingUntil = i + period;
                output[i] = double.NaN;
                continue;
            }

            window[i % period] = NavelPrice.Calculate(o, h, l, c);
            // Match TSLab SMA: use all available prices until the first full
            // window, which ends at index period - 1 (including period = 1).
            int size = Math.Min(i + 1, period);
            output[i] = i < missingUntil ? double.NaN : Mean(window[..size]);
        }
        return output;
    }

    private static double Mean(ReadOnlySpan<double> prices)
    {
        if (prices.Length == 1) return prices[0];
        // Recompute from at most 60 prices. An expired spike cannot affect
        // later windows. Neumaier summation keeps small terms during cancellation.
        double average = Sum(prices, 1, out double min, out double max) / prices.Length;
        if (!double.IsFinite(average))
        {
            // Sixty finite prices scaled by 1/64 cannot overflow their sum.
            average = Sum(prices, 1.0 / 64, out _, out _) / prices.Length * 64;
        }
        // Keep a flat window exactly flat, including at the limits of double.
        return Math.Clamp(average, min, max);
    }

    private static double Sum(ReadOnlySpan<double> prices, double scale, out double min, out double max)
    {
        min = max = prices[0];
        double sum = 0, correction = 0;
        foreach (double price in prices)
        {
            if (price < min) min = price;
            if (price > max) max = price;
            double term = price * scale;
            double next = sum + term;
            correction += Math.Abs(sum) >= Math.Abs(term)
                ? (sum - next) + term
                : (term - next) + sum;
            sum = next;
        }
        return sum + correction;
    }
}
