using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fisher Transform m11", "Преобразование Фишера m11")]
[HelperName("Fisher Transform m11", Language = Constants.En)]
[HelperName("Преобразование Фишера m11", Language = Constants.Ru)]
[BlockDescription(nameof(FisherM11))]
[BlockHelperDescription(nameof(FisherM11), Constants.Ru)]
[BlockHelperDescription(nameof(FisherM11), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FisherM11 : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int Period { get; set; } = 10;

    [HelperName("Price smoothing", Constants.En)]
    [HelperName("Сглаживание цены", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0", Max = "0.9999", Step = "0.1", EditorMin = "0", EditorMax = "0.9999")]
    public double PriceSmoothing { get; set; } = 0.3;

    [HelperName("Index smoothing", Constants.En)]
    [HelperName("Сглаживание индекса", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0", Max = "0.9999", Step = "0.1", EditorMin = "0", EditorMax = "0.9999")]
    public double IndexSmoothing { get; set; } = 0.3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        double a = PriceSmoothing, b = IndexSmoothing;
        if (n is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(Period));
        if (!(a >= 0 && a <= 0.9999)) throw new ArgumentOutOfRangeException(nameof(PriceSmoothing));
        if (!(b >= 0 && b <= 0.9999)) throw new ArgumentOutOfRangeException(nameof(IndexSmoothing));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        // Circular monotone queues hold the two extrema of the midpoints.
        Span<double> window = stackalloc double[n];
        Span<int> highs = stackalloc int[n], lows = stackalloc int[n];
        int highStart = 0, highEnd = 0, lowStart = 0, lowEnd = 0, valid = 0;
        double position = 0, index = 0;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double h = bar.High, l = bar.Low;
            if (!double.IsFinite(h) || !double.IsFinite(l))
            {
                highStart = highEnd = lowStart = lowEnd = valid = 0;
                position = index = 0;
                output[i] = double.NaN;
                continue;
            }

            double sum = h + l;
            double mid = double.IsFinite(sum) ? sum * 0.5 : h * 0.5 + l * 0.5;
            if (highStart < highEnd && highs[highStart % n] <= i - n) ++highStart;
            if (lowStart < lowEnd && lows[lowStart % n] <= i - n) ++lowStart;
            while (highStart < highEnd && window[highs[(highEnd - 1) % n] % n] <= mid) --highEnd;
            while (lowStart < lowEnd && window[lows[(lowEnd - 1) % n] % n] >= mid) --lowEnd;
            highs[highEnd++ % n] = lows[lowEnd++ % n] = i;
            window[i % n] = mid;
            if (++valid < n)
            {
                output[i] = double.NaN;
                continue;
            }

            double top = window[highs[highStart % n] % n], bottom = window[lows[lowStart % n] % n];
            // A zero range supplies neutral input. Previous readings decay normally.
            double z = 0;
            if (top != bottom)
            {
                double scale = double.IsFinite(top - bottom) ? 1 : 0.5;
                z = 2 * ((mid * scale - bottom * scale) / (top * scale - bottom * scale)) - 1;
            }
            position = a * position + (1 - a) * z;
            // Only the logarithm uses the clipped value. Keep the m11 scale.
            double x = Math.Clamp(position, -0.999, 0.999);
            index = b * index + (1 - b) * Math.Log((1 + x) / (1 - x));
            output[i] = index;
        }
        return output;
    }
}
