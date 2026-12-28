using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fractal Dimension Index (FDI)", "Индекс фрактальной размерности (FDI)")]
[HelperName("Fractal Dimension Index (FDI)", Language = Constants.En)]
[HelperName("Индекс фрактальной размерности (FDI)", Language = Constants.Ru)]
[BlockDescription(nameof(FractalDimensionIndex))]
[BlockHelperDescription(nameof(FractalDimensionIndex), Constants.Ru)]
[BlockHelperDescription(nameof(FractalDimensionIndex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FractalDimensionIndex : IStreamHandler
{
    [HelperName("Lookback period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FractalDimensionIndex) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "60", Min = "2", Max = "100", Step = "2", EditorMin = "2", EditorMax = "100")]
    public int Length { get; set; } = 60;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(FractalDimensionIndex) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int Smooth { get; set; } = 5;

    // Keep the spelling used by the original handler.
    [HelperName("Linear weighting", Constants.En)]
    [HelperName("Линейные веса", Constants.Ru)]
    [BlockDescription(nameof(FractalDimensionIndex) + "." + nameof(LinearWeigthed))]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(LinearWeigthed), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalDimensionIndex) + "." + nameof(LinearWeigthed), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool LinearWeigthed { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Length, smooth = Smooth;
        bool weighted = LinearWeigthed;
        if (n is < 2 or > 100) throw new ArgumentOutOfRangeException(nameof(Length));
        if (smooth is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(Smooth));

        ReadOnlySpan<double> prices = source as double[] ?? source.ToArray();
        var output = new double[prices.Length];
        double dx2 = 1.0 / (n * n);
        double divisor = Math.Log(2 * n);
        double alpha = 2.0 / (smooth + 1);
        int valid = 0;
        double average = 0;
        for (int i = 0; i < prices.Length; i++)
        {
            valid = double.IsFinite(prices[i]) ? valid + 1 : 0;
            if (valid < n)
            {
                output[i] = double.NaN;
                continue;
            }

            var window = prices.Slice(i + 1 - n, n);
            double high = window[0], low = high;
            foreach (double price in window)
            {
                high = Math.Max(high, price);
                low = Math.Min(low, price);
            }

            // A flat window has only horizontal steps. The linear weights
            // also sum to n - 1, so the path is the same in both cases.
            double length = (n - 1.0) / n;
            if (high != low)
            {
                // Prevent overflow when finite endpoints have opposite signs.
                double scale = double.IsFinite(high - low) ? 1 : 0.5;
                double range = high * scale - low * scale;
                double total = 0;
                for (int j = 1; j < window.Length; j++)
                {
                    double dy = (window[j] * scale - window[j - 1] * scale) / range;
                    double segment = Math.Sqrt(dx2 + dy * dy);
                    total += weighted ? j * segment : segment;
                }
                length = weighted ? 2 * total / n : total;
            }

            double index = 1 + Math.Log(2 * length) / divisor;
            average = valid == n || smooth == 1 ? index : average + alpha * (index - average);
            output[i] = average;
        }
        return output;
    }
}
