using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Linear Regression Slope", "Наклон линейной регрессии")]
[HelperName("Linear Regression Slope", Language = Constants.En)]
[HelperName("Наклон линейной регрессии", Language = Constants.Ru)]
[BlockDescription(nameof(LinearRegressionSlope))]
[BlockHelperDescription(nameof(LinearRegressionSlope), Constants.Ru)]
[BlockHelperDescription(nameof(LinearRegressionSlope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LinearRegressionSlope : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionSlope) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(LinearRegressionSlope) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionSlope) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var output = new double[source.Count];
        // The original leaves the first n bars at zero. A single point
        // has no defined slope and this block returns zero for that case.
        int n = Math.Clamp(Length, 1, 100);
        if (n == 1 || n >= output.Length) return output;

        // For equally spaced x = 0..n-1, sum((x-mean(x))^2) = n*(n^2-1)/12.
        // Pair the opposite weights around the midpoint before multiplying.
        // This removes the price level and preserves small moves on a high base.
        // The factor 600 includes the original x100 scale and doubled weights.
        double scale = 600.0 / (n * (n * n - 1));
        int half = n / 2;
        for (int i = n; i < output.Length; i++)
        {
            // The middle price has zero weight for odd n, but a missing
            // observation anywhere in the window must invalidate the fit.
            if ((n & 1) != 0 && !double.IsFinite(source[i - half]))
            {
                output[i] = double.NaN;
                continue;
            }

            int first = i - n + 1;
            double sum = 0;
            for (int j = 0; j < half; j++)
                sum += (n - 1 - 2 * j) * (source[i - j] - source[first + j]);

            double slope = scale * sum;
            output[i] = double.IsFinite(slope) ? slope : double.NaN;
        }
        return output;
    }
}
