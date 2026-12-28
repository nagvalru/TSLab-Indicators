using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variation Index (iVAR)", "Индекс вариации (iVAR)")]
[HelperName("Variation Index (iVAR)", Language = Constants.En)]
[HelperName("Индекс вариации (iVAR)", Language = Constants.Ru)]
[BlockDescription(nameof(iVAR))]
[BlockHelperDescription(nameof(iVAR), Constants.Ru)]
[BlockHelperDescription(nameof(iVAR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class iVAR : IStreamHandler
{
    [HelperName("Exponent", Constants.En)]
    [HelperName("Степень двойки", Constants.Ru)]
    [BlockDescription(nameof(iVAR) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(iVAR) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(iVAR) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20")]
    public int Length { get; set; } = 5;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(iVAR) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(iVAR) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(iVAR) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "3", Min = "2", Max = "15", Step = "1", EditorMin = "0", EditorMax = "15")]
    public int Smooth { get; set; } = 3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Length, smooth = Smooth;
        if (n is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Length));
        if (smooth is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(Smooth));

        var bars = source.Bars;
        int count = bars.Count, window = 1 << n;
        if (count == 0) return Array.Empty<double>();
        var result = new double[count];
        Array.Fill(result, double.NaN, 0, Math.Min(window - 1, count));
        if (count < window) return result;

        var highs = new double[count];
        var lows = new double[count];
        for (int i = 0; i < count; ++i)
        {
            var bar = bars[i];
            double h = bar?.High ?? double.NaN, l = bar?.Low ?? double.NaN;
            if (!double.IsFinite(h) || !double.IsFinite(l) || h < l)
                h = l = double.NaN;
            highs[i] = h;
            lows[i] = l;
        }

        // Regress log2(sum of ranges) on log2(segment length) = 0, ..., n.
        // Using centered weights also changes the sign of the fitted slope.
        var sums = new double[window];
        for (int j = 0; j <= n; ++j)
        {
            int width = 1 << j;
            if (j != 0)
            {
                // Combine adjacent halves in reverse order to keep both available.
                for (int i = count - 1; i >= width - 1; --i)
                {
                    highs[i] = Math.Max(highs[i], highs[i - width / 2]);
                    lows[i] = Math.Min(lows[i], lows[i - width / 2]);
                }
            }
            Accumulate(highs, lows, sums, result, width, n * 0.5 - j);
        }
        double denominator = n * (n + 1) * (n + 2) / 12.0;
        for (int i = window - 1; i < count; ++i)
            result[i] /= denominator;

        return smooth == 0 ? result : new JMA { Length = smooth, Phase = 0 }.Execute(result);
    }

    // A window crosses at most one fixed chunk boundary. For each alignment
    // modulo width, join the previous chunk's suffix to the current prefix.
    // No subtraction of expired ranges or propagation of gaps to later windows.
    private static void Accumulate(double[] highs, double[] lows, double[] sums,
        double[] result, int width, double weight)
    {
        int window = sums.Length;
        for (int first = window - 1; first < result.Length;)
        {
            for (int k = window - 1; k >= width; --k)
            {
                int i = first - window + k;
                sums[k] = highs[i] - lows[i] + (k + width < window ? sums[k + width] : 0);
            }
            int take = Math.Min(window, result.Length - first);
            for (int k = 0; k < take; ++k)
            {
                int i = first + k;
                sums[k] = highs[i] - lows[i] + (k >= width ? sums[k - width] : 0);
                double total = sums[k] + (k + width < window ? sums[k + width] : 0);
                if (double.IsPositiveInfinity(total))
                {
                    // Scale extreme finite prices before subtracting and summing.
                    double scale = 2.0 * window;
                    total = 0;
                    for (int end = i; end > i - window; end -= width)
                        total += highs[end] / scale - lows[end] / scale;
                    result[i] += weight * (Math.Log2(total) + Math.Log2(scale));
                }
                else
                    result[i] += total > 0 ? weight * Math.Log2(total) : double.NaN;
            }
            first += take;
        }
    }
}
