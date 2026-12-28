using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Coefficient of Determination (R²)", "Коэффициент детерминации (R²)")]
[HelperName("Coefficient of Determination (R²)", Language = Constants.En)]
[HelperName("Коэффициент детерминации (R²)", Language = Constants.Ru)]
[BlockDescription(nameof(RSquared))]
[BlockHelperDescription(nameof(RSquared), Constants.Ru)]
[BlockHelperDescription(nameof(RSquared), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RSquared : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(RSquared) + "." + nameof(RSQPeriod))]
    [BlockHelperDescription(nameof(RSquared) + "." + nameof(RSQPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSquared) + "." + nameof(RSQPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "RSQPeriod", NotOptimized = false)]
    public int RSQPeriod { get; set; } = 10;

    // With an intercept and one predictor (bar number), R² is the square
    // of Pearson's r. Each window ends on the bar that receives the result.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(RSQPeriod, 5, 100);
        int count = source.Count;
        var result = new double[count];
        double center = (n - 1) * 0.5;
        double xx = n * (n * n - 1) / 12.0;
        Span<double> window = stackalloc double[n];
        int valid = 0;
        for (int i = 0; i < count; i++)
        {
            double current = source[i];
            valid = double.IsFinite(current) ? valid + 1 : 0;
            if (valid < n)
            {
                result[i] = double.NaN;
                continue;
            }

            // Work relative to the latest observation. This keeps small changes
            // on a large price level and avoids subtracting two large squares.
            // Halve the inputs if the origin could overflow the subtraction
            // against the opposite extreme (half the spacing at MaxValue).
            double factor = Math.Abs(current) >= Math.ScaleB(1, 970) ? 0.5 : 1;
            double origin = current * factor;
            double max = 0, sum = 0;
            int first = i - n + 1;
            for (int j = 0; j < n; j++)
            {
                double y = source[first + j] * factor - origin;
                window[j] = y;
                sum += y;
                max = Math.Max(max, Math.Abs(y));
            }
            if (max == 0) continue; // Flat prices: define the otherwise undefined 0/0 as zero.

            // Rescaling leaves correlation unchanged. Extremely small differences
            // may be subnormal, so divide directly rather than taking 1/max.
            if (max < 1e-140 || max > 1e140)
            {
                sum = 0;
                for (int j = 0; j < n; j++)
                {
                    window[j] /= max;
                    sum += window[j];
                }
            }
            double mean = sum / n;
            double yy = 0, xy = 0;
            for (int j = 0; j < n; j++)
            {
                double y = window[j] - mean;
                yy += y * y;
                xy += (j - center) * y;
            }
            result[i] = Math.Min(1, xy * xy / (xx * yy));
        }
        return result;
    }
}
