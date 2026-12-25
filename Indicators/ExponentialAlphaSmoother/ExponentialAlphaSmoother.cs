using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

// Keep the original global type and property name for exported TSLab scripts.
[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Exponential Smoothing", "Экспоненциальное сглаживание")]
[HelperName("Exponential Smoothing", Language = Constants.En)]
[HelperName("Экспоненциальное сглаживание", Language = Constants.Ru)]
[BlockDescription(nameof(ExponentialAlphaSmoother))]
[BlockHelperDescription(nameof(ExponentialAlphaSmoother), Constants.Ru)]
[BlockHelperDescription(nameof(ExponentialAlphaSmoother), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExponentialAlphaSmoother : IHandler, IStreamHandler
{
    [HelperName("Smoothing factor", Constants.En)]
    [HelperName("Коэффициент сглаживания", Constants.Ru)]
    [BlockDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(ExponentialAlphaSmoother) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.30", Min = "0.01", Max = "1.0", Step = "0.01")]
    public double Alpha { get; set; } = 0.30d;

    public IList<double> Execute(IList<double> source)
    {
        if (source == null || source.Count == 0)
            return Array.Empty<double>();

        int count = source.Count;
        var result = new double[count];
        // The editor offers 0.01..1. Retain the old bounds for direct calls and saved scripts.
        double alpha = double.IsFinite(Alpha) ? Math.Clamp(Alpha, 0d, 1d) : 0.30d;

        // Unit weight means the input itself. Subtracting a large previous value
        // and adding it back could otherwise erase a small price or overflow.
        if (alpha == 1d)
        {
            for (int i = 0; i < count; i++)
                result[i] = source[i];
            return result;
        }

        // Seed with the first observation. There is no warm-up window and no
        // state shared across instruments. A NaN propagates through the recurrence.
        double level = result[0] = source[0];
        for (int i = 1; i < count; i++)
        {
            double value = source[i];
            double difference = value - level;
            // Keep the original operation order except when finite inputs of
            // opposite signs overflow on subtraction. Their weighted mean is finite.
            level = double.IsInfinity(difference) && double.IsFinite(value) && double.IsFinite(level)
                ? (1d - alpha) * level + alpha * value
                : level + alpha * difference;
            result[i] = level;
        }
        return result;
    }
}
