using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Smoothed Fast Trend Line (JFatl)", "Сглаженная быстрая линия тренда (JFatl)")]
[HelperName("Smoothed Fast Trend Line (JFatl)", Language = Constants.En)]
[HelperName("Сглаженная быстрая линия тренда (JFatl)", Language = Constants.Ru)]
[BlockDescription(nameof(JFatl))]
[BlockHelperDescription(nameof(JFatl), Constants.Ru)]
[BlockHelperDescription(nameof(JFatl), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class JFatl : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(JFatl) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 5;

    [HelperName("Phase", Constants.En)]
    [HelperName("Фаза", Constants.Ru)]
    [BlockDescription(nameof(JFatl) + "." + nameof(Phase))]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Phase), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatl) + "." + nameof(Phase), Constants.En)]
    [HandlerParameter(true, "100", Min = "-100", Max = "100", Step = "10", EditorMin = "-100", EditorMax = "100", Name = "Phase", NotOptimized = false)]
    public int Phase { get; set; } = 100;

    // The legacy implementation seeds the smoother with 39 copies of bar 39.
    // Keep that private seed once it is known. Never write it into past bars.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Length, 1, 50);
        int phase = Math.Clamp(Phase, -100, 100);
        var values = new double[source.Count];
        ReadOnlySpan<double> weights = FastAdaptiveTrendLine.Weights;
        int first = 0;
        for (int end = 0; end <= values.Length; end++)
        {
            if (end < values.Length)
            {
                double input = source[end];
                if (double.IsFinite(input))
                {
                    values[end] = input;
                    continue;
                }
                values[end] = double.NaN;
            }
            var segment = values.AsSpan(first, end - first);
            // Work backwards: each weighted sum still sees only unfiltered inputs.
            for (int i = segment.Length - 1; i >= weights.Length; i--)
            {
                double sum = 0;
                for (int k = 0; k < weights.Length; k++)
                    sum += weights[k] * segment[i - k];
                segment[i] = sum;
            }
            if (segment.Length > period + 60)
                PhaseSmoother.Apply(segment, period, phase, weights.Length);
            first = end + 1;
        }
        return values;
    }
}
