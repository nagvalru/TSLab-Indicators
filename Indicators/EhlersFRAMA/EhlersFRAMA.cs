using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Fractal Adaptive Moving Average (FRAMA)", "Фрактальная адаптивная средняя Элерса (FRAMA)")]
[HelperName("Ehlers Fractal Adaptive Moving Average (FRAMA)", Language = Constants.En)]
[HelperName("Фрактальная адаптивная средняя Элерса (FRAMA)", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersFRAMA))]
[BlockHelperDescription(nameof(EhlersFRAMA), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersFRAMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY | TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersFRAMA : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersFRAMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersFRAMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersFRAMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "16", Min = "2", Max = "200", Step = "2", EditorMin = "2")]
    public int Period { get; set; } = 16;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.Count, source, null);
    }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        return Calculate(bars.Count, null, bars);
    }

    private double[] Calculate(int count, IList<double>? series, IReadOnlyList<TSLab.DataSource.IDataBar>? bars)
    {
        int n = Period;
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(Period));
        var output = new double[count];
        // An odd length rounds up. Avoid overflow and large allocations on short histories.
        if (n >= count)
        {
            for (int i = 0; i < count; ++i) output[i] = Close(i);
            return output;
        }
        n += n & 1;
        int half = n / 2;

        // Only the most recent half needs monotone queues. A circular buffer holds
        // its extrema until they become the extrema of the preceding half.
        Span<int> highs = half <= 128 ? stackalloc int[half] : new int[half];
        Span<int> lows = half <= 128 ? stackalloc int[half] : new int[half];
        Span<double> olderHigh = half <= 128 ? stackalloc double[half] : new double[half];
        Span<double> olderLow = half <= 128 ? stackalloc double[half] : new double[half];
        int h0 = 0, h1 = 0, l0 = 0, l1 = 0;
        for (int i = 0; i < count; i++)
        {
            double price = Close(i), hi = High(i), lo = Low(i);
            if (h0 < h1 && highs[h0 % half] <= i - half) h0++;
            if (l0 < l1 && lows[l0 % half] <= i - half) l0++;
            while (h0 < h1 && High(highs[(h1 - 1) % half]) <= hi) h1--;
            while (l0 < l1 && Low(lows[(l1 - 1) % half]) >= lo) l1--;
            highs[h1++ % half] = lows[l1++ % half] = i;
            double top = High(highs[h0 % half]), bottom = Low(lows[l0 % half]);
            int slot = i % half;
            if (i < n)
            {
                output[i] = price;
            }
            else
            {
                double alpha = Weight(top, bottom, olderHigh[slot], olderLow[slot]);
                double previous = output[i - 1];
                // Preserve constants exactly and avoid overflowing opposite-sign differences.
                double change = price - previous;
                output[i] = alpha == 1 ? price : double.IsFinite(change)
                    ? previous + alpha * change
                    : alpha * price + (1 - alpha) * previous;
            }
            olderHigh[slot] = top;
            olderLow[slot] = bottom;
        }
        return output;

        static double Value(double x) => double.IsNaN(x) ? 0 : x;
        double Close(int i) => Value(series is null ? bars![i].Close : series[i]);
        double High(int i) => Value(series is null ? bars![i].High : series[i]);
        double Low(int i) => Value(series is null ? bars![i].Low : series[i]);
    }

    private static double Weight(double high1, double low1, double high2, double low2)
    {
        if (high1 == low1 || high2 == low2) return 1;
        double high = Math.Max(high1, high2), low = Math.Min(low1, low2);
        // Divide each range separately. Even two finite ranges may overflow when added.
        double scale = double.IsFinite(high - low) ? 1 : 0.5;
        double range = high * scale - low * scale;
        if (range <= 0) return 1;
        double ratio = (high1 * scale - low1 * scale) / range
                     + (high2 * scale - low2 * scale) / range;
        // The two halves are equally long, so dimension - 1 = log2(ratio).
        // If they do not overlap the unbounded weight would be at least one.
        return ratio <= 1 ? 1 : Math.Clamp(Math.Exp(-4.6 * Math.Log2(ratio)), 0.01, 1);
    }
}
