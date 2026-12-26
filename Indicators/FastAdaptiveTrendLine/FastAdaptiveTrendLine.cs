using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fast Adaptive Trend Line (FATL)", "Быстрая линия тренда FATL")]
[HelperName("Fast Adaptive Trend Line (FATL)", Language = Constants.En)]
[HelperName("Быстрая линия тренда FATL", Language = Constants.Ru)]
[BlockDescription(nameof(FastAdaptiveTrendLine))]
[BlockHelperDescription(nameof(FastAdaptiveTrendLine), Constants.Ru)]
[BlockHelperDescription(nameof(FastAdaptiveTrendLine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FastAdaptiveTrendLine : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    // FATL low-pass coefficients, newest sample first. Preserve the published
    // decimal precision and the summation order (www.mql5.com/en/articles/32).
    internal static ReadOnlySpan<double> Weights =>
    [
        0.4360409450, 0.3658689069, 0.2460452079, 0.1104506886,
        -0.0054034585, -0.0760367731, -0.0933058722, -0.0670110374,
        -0.0190795053, 0.0259609206, 0.0502044896, 0.0477818607,
        0.0249252327, -0.0047706151, -0.0272432537, -0.0338917071,
        -0.0244141482, -0.0055774838, 0.0128149838, 0.0226522218,
        0.0208778257, 0.0100299086, -0.0036771622, -0.0136744850,
        -0.0160483392, -0.0108597376, -0.0016060704, 0.0069480557,
        0.0110573605, 0.0095711419, 0.0040444064, -0.0023824623,
        -0.0067093714, -0.0072003400, -0.0047717710, 0.0005541115,
        0.0007860160, 0.0130129076, 0.0040364019,
    ];

    public IList<double> Execute(IList<double> source) => Calculate(source);

    internal static IList<double> Calculate(IList<double> source) => Apply(source, Weights);

    // Both trend filters leave the first full window unchanged. The first
    // weighted sum is on bar 40 for FATL and bar 66 for SATL, counting from 1.
    internal static IList<double> Apply(IList<double> source, ReadOnlySpan<double> weights)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0)
            return Array.Empty<double>();

        var result = new double[source.Count];
        for (int i = 0; i < result.Length; i++)
        {
            double sample = source[i];
            result[i] = double.IsFinite(sample) ? sample : double.NaN;
        }

        // Work backwards on a private copy: every input at i or earlier is still
        // untouched. Each missing value affects only the windows containing it.
        for (int i = result.Length - 1; i >= weights.Length; i--)
        {
            double sum = 0;
            for (int lag = 0; lag < weights.Length; lag++)
                sum += weights[lag] * result[i - lag];

            // With signed weights the partial sum can overflow before cancellation.
            if (double.IsInfinity(sum))
            {
                sum = 0;
                for (int lag = 0; lag < weights.Length; lag++)
                    sum += weights[lag] * (result[i - lag] * 0.25);
                sum *= 4;
            }

            result[i] = sum;
        }

        return result;
    }
}
