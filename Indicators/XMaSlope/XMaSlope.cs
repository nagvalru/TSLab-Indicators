using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Moving Average Slope", "Наклон скользящей средней")]
[HelperName("Moving Average Slope", Language = Constants.En)]
[HelperName("Наклон скользящей средней", Language = Constants.Ru)]
[BlockDescription(nameof(XMaSlope))]
[BlockHelperDescription(nameof(XMaSlope), Constants.Ru)]
[BlockHelperDescription(nameof(XMaSlope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class XMaSlope : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Bars to compare", Constants.En)]
    [HelperName("Число баров", Constants.Ru)]
    [BlockDescription(nameof(XMaSlope) + "." + nameof(BarsNumber))]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(BarsNumber), Constants.Ru)]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(BarsNumber), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "10", Step = "1", Name = "BarsNumber", NotOptimized = false)]
    public int BarsNumber { get; set; } = 1;

    [HelperName("Threshold", Constants.En)]
    [HelperName("Порог", Constants.Ru)]
    [BlockDescription(nameof(XMaSlope) + "." + nameof(Sense))]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(Sense), Constants.Ru)]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(Sense), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "20", Step = "0.1", Name = "Sense", NotOptimized = false)]
    public double Sense { get; set; } = 3;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(XMaSlope) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", Name = "Smooth", NotOptimized = false)]
    public int Smooth { get; set; } = 0;

    [HelperName("Smoothing phase", Constants.En)]
    [HelperName("Фаза сглаживания", Constants.Ru)]
    [BlockDescription(nameof(XMaSlope) + "." + nameof(SmoothPhase))]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(SmoothPhase), Constants.Ru)]
    [BlockHelperDescription(nameof(XMaSlope) + "." + nameof(SmoothPhase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "1", Name = "SmoothPhase", NotOptimized = false)]
    public int SmoothPhase { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int lag = Math.Clamp(BarsNumber, 1, 10);
        double threshold = double.IsFinite(Sense) ? Math.Clamp(Sense, 0, 20) : 3;
        int period = Math.Clamp(Smooth, 0, 20);
        int phase = Math.Clamp(SmoothPhase, -100, 100);
        var output = new double[source.Count];
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double current = source[i];
            if (double.IsFinite(current))
            {
                // Use the entire signed difference over lag bars. Equality
                // belongs to the zero band. The first lag values stay zero.
                if (i - start < lag) continue;
                double change = current - source[i - lag];
                if (double.IsFinite(change))
                {
                    if (Math.Abs(change) > threshold) output[i] = change;
                    continue;
                }
            }

            // A gap separates both the comparisons and the smoothing runs.
            SmoothRun(output.AsSpan(start, i - start), period, phase);
            output[i] = double.NaN;
            start = i + 1;
        }
        SmoothRun(output.AsSpan(start), period, phase);
        return output;
    }

    private static void SmoothRun(Span<double> changes, int period, int phase)
    {
        if (period > 0 && changes.Length > period + 60)
            PhaseSmoother.Apply(changes, period, phase, seedBars: 0);
    }
}
