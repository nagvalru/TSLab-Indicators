using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Rate of Change (ROC)", "Темп изменения (ROC)")]
[HelperName("Rate of Change (ROC)", Language = Constants.En)]
[HelperName("Темп изменения (ROC)", Language = Constants.Ru)]
[BlockDescription(nameof(ROC))]
[BlockHelperDescription(nameof(ROC), Constants.Ru)]
[BlockHelperDescription(nameof(ROC), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ROC : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ROC) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 15;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(ROC) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "Smooth", NotOptimized = false)]
    public int Smooth { get; set; }

    [HelperName("Absolute value", Constants.En)]
    [HelperName("По модулю", Constants.Ru)]
    [BlockDescription(nameof(ROC) + "." + nameof(Abs))]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Abs), Constants.Ru)]
    [BlockHelperDescription(nameof(ROC) + "." + nameof(Abs), Constants.En)]
    [HandlerParameter(true, "false", Name = "Abs", NotOptimized = true)]
    public bool Abs { get; set; }

    // Each result depends on the two endpoints only. A missing intermediate
    // price is irrelevant unless it is one of those endpoints on a later bar.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Period, 1, 100);
        int smoothing = Math.Clamp(Smooth, 0, 20);
        bool absolute = Abs;
        var result = new double[source.Count];
        Array.Fill(result, double.NaN, 0, Math.Min(period, result.Length));
        int start = period;
        for (int i = period; i < result.Length; i++)
        {
            double current = source[i], previous = source[i - period];
            if (previous != 0 && double.IsFinite(previous) && double.IsFinite(current))
            {
                // Subtract first to preserve small changes. For opposite signs
                // the difference can overflow even when the ratio is finite.
                double change = current - previous;
                double percent = 100 * (double.IsFinite(change)
                    ? change / previous
                    : current / previous - 1);
                if (double.IsFinite(percent))
                {
                    result[i] = absolute ? Math.Abs(percent) : percent;
                    continue;
                }
            }

            ApplySmoothing(result, start, i, smoothing);
            result[i] = double.NaN;
            start = i + 1;
        }
        ApplySmoothing(result, start, result.Length, smoothing);
        return result;
    }

    // Apply the same zero-phase setting as JMA to each valid run in place.
    // JMA passes the first length + 60 samples through unchanged.
    private static void ApplySmoothing(double[] result, int start, int end, int length)
    {
        if (length > 0 && end - start > length + 60)
            PhaseSmoother.Apply(result.AsSpan(start, end - start), length, phase: 0, seedBars: 0);
    }
}
