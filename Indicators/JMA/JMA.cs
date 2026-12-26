using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Moving Average with Phase Control (JMA)", "Адаптивная средняя с настройкой фазы (JMA)")]
[HelperName("Adaptive Moving Average with Phase Control (JMA)", Language = Constants.En)]
[HelperName("Адаптивная средняя с настройкой фазы (JMA)", Language = Constants.Ru)]
[BlockDescription(nameof(JMA))]
[BlockHelperDescription(nameof(JMA), Constants.Ru)]
[BlockHelperDescription(nameof(JMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class JMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(JMA) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(JMA) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(JMA) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "7", Min = "0", Max = "80", Step = "1", EditorMin = "0", EditorMax = "80", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 7;

    [HelperName("Phase", Constants.En)]
    [HelperName("Фаза", Constants.Ru)]
    [BlockDescription(nameof(JMA) + "." + nameof(Phase))]
    [BlockHelperDescription(nameof(JMA) + "." + nameof(Phase), Constants.Ru)]
    [BlockHelperDescription(nameof(JMA) + "." + nameof(Phase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "25", EditorMin = "-100", EditorMax = "100", Name = "Phase", NotOptimized = false)]
    public int Phase { get; set; } = 0;

    // Each run of finite input starts a new calculation. The first Length+60
    // bars remain unchanged while the smoother initializes its range and slope.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Length, 0, 80);
        int phase = Math.Clamp(Phase, -100, 100);
        var values = new double[source.Count];
        int start = 0;
        for (int i = 0; i < values.Length; ++i)
        {
            double sample = source[i];
            if (double.IsFinite(sample))
            {
                values[i] = sample;
                continue;
            }

            Smooth(values.AsSpan(start, i - start), period, phase);
            values[i] = double.NaN;
            start = i + 1;
        }
        Smooth(values.AsSpan(start), period, phase);
        return values;
    }

    private static void Smooth(Span<double> prices, int period, int phase)
    {
        // JMA acts directly on prices. No initial FATL filter or constant seed.
        if (prices.Length > period + 60)
            PhaseSmoother.Apply(prices, period, phase, seedBars: 0);
    }
}
