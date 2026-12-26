using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Slope-Adjusted Average (ILRS)", "Средняя с учётом наклона (ILRS)")]
[HelperName("Slope-Adjusted Average (ILRS)", Language = Constants.En)]
[HelperName("Средняя с учётом наклона (ILRS)", Language = Constants.Ru)]
[BlockDescription(nameof(ILRS))]
[BlockHelperDescription(nameof(ILRS), Constants.Ru)]
[BlockHelperDescription(nameof(ILRS), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ILRS : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ILRS) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(ILRS) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ILRS) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "3", Max = "30", Step = "1", EditorMin = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 15;

    // The source passes the first n samples through unchanged, even though
    // an n-point fit is possible on bar n. Its first fit is on bar n+1.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        var result = new double[source.Count];
        if (n < 1)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        int start = n == 1 ? result.Length : Math.Min(n, result.Length);
        for (int i = 0; i < start; i++)
            result[i] = double.IsFinite(source[i]) ? source[i] : double.NaN;
        if (start == result.Length) return result;

        // x = 0..n-1. The fitted line at mean(x)+1 equals mean(price)
        // plus one bar's slope. Use doubled centered coordinates, so the
        // multiplier is 6 / (n*(n^2-1)). Convert before any integer products.
        double scale = 6.0 / (n * ((double)n * n - 1));
        for (int i = start; i < result.Length; i++)
        {
            // Center prices on a nearby value to keep small price changes
            // significant. Recompute the short window to avoid accumulated
            // drift and recover as soon as a missing value leaves the window.
            double reference = source[i];
            double sum = 0, moment = 0;
            int first = i - n + 1;
            for (int j = 0; j < n; j++)
            {
                double delta = source[first + j] - reference;
                sum += delta;
                moment += (2.0 * j - (n - 1)) * delta;
            }
            double value = reference + (sum / n + moment * scale);
            result[i] = double.IsFinite(value) ? value : double.NaN;
        }
        return result;
    }
}
