using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Gaussian Filter", "Фильтр Гаусса")]
[HelperName("Gaussian Filter", Language = Constants.En)]
[HelperName("Фильтр Гаусса", Language = Constants.Ru)]
[BlockDescription(nameof(GaussianFilter))]
[BlockHelperDescription(nameof(GaussianFilter), Constants.Ru)]
[BlockHelperDescription(nameof(GaussianFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class GaussianFilter : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(GaussianFilter) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(GaussianFilter) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(GaussianFilter) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "50", Step = "1", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 20;

    [HelperName("Order", Constants.En)]
    [HelperName("Порядок", Constants.Ru)]
    [BlockDescription(nameof(GaussianFilter) + "." + nameof(Order))]
    [BlockHelperDescription(nameof(GaussianFilter) + "." + nameof(Order), Constants.Ru)]
    [BlockHelperDescription(nameof(GaussianFilter) + "." + nameof(Order), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "12", Step = "1", Name = "Order", NotOptimized = false)]
    public int Order { get; set; } = 2;

    // Each stage uses this bar's output of the preceding stage and its
    // own previous value. The cascade is equivalent to the expanded
    // binomial recurrence without cancellation between large terms.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(Order, 1, 12);
        int length = Math.Max(2, Length);
        var output = new double[source.Count];

        // 1-cos(2*pi/L) = 2*sin(pi/L)^2. Rationalize the positive
        // root of alpha^2 + 2*beta*alpha - 2*beta = 0.
        double sin = Math.Sin(Math.PI / length);
        double beta = 2 * sin * sin / (Math.Pow(2, 1.0 / n) - 1);
        double alpha = 2 * beta / (beta + Math.Sqrt(beta * beta + 2 * beta));

        Span<double> state = stackalloc double[12];
        state.Clear();
        for (int i = 0; i < output.Length; i++)
        {
            double sample = source[i];
            if (!double.IsFinite(sample))
            {
                // A missing sample does not overwrite the last valid state.
                output[i] = double.NaN;
                continue;
            }

            // Preserve the original start: the first n bars are ignored
            // and the first filtered sample starts with all stages at zero.
            if (i < n)
                continue;

            for (int stage = 0; stage < n; stage++)
            {
                double old = state[stage];
                double delta = sample - old;
                // Opposite signs can overflow the difference of two finite values.
                sample = double.IsFinite(delta)
                    ? old + alpha * delta
                    : (1 - alpha) * old + alpha * sample;
                state[stage] = sample;
            }
            output[i] = sample;
        }
        return output;
    }
}
