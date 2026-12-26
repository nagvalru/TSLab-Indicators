using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Trend-Adjusted EMA", "EMA с поправкой на тренд")]
[HelperName("Trend-Adjusted EMA", Language = Constants.En)]
[HelperName("EMA с поправкой на тренд", Language = Constants.Ru)]
[BlockDescription(nameof(TrendAdjustedEMA))]
[BlockHelperDescription(nameof(TrendAdjustedEMA), Constants.Ru)]
[BlockHelperDescription(nameof(TrendAdjustedEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrendAdjustedEMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Alpha", Constants.En)]
    [HelperName("Альфа", Constants.Ru)]
    [BlockDescription(nameof(TrendAdjustedEMA) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(TrendAdjustedEMA) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendAdjustedEMA) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.2", Min = "0.1", Max = "0.8", Step = "0.1", Name = "Alpha", NotOptimized = false)]
    public double Alpha { get; set; } = 0.2;

    [HelperName("Beta", Constants.En)]
    [HelperName("Бета", Constants.Ru)]
    [BlockDescription(nameof(TrendAdjustedEMA) + "." + nameof(Beta))]
    [BlockHelperDescription(nameof(TrendAdjustedEMA) + "." + nameof(Beta), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendAdjustedEMA) + "." + nameof(Beta), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0.1", Max = "0.8", Step = "0.1", Name = "Beta", NotOptimized = false)]
    public double Beta { get; set; } = 0.3;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        if (result.Length == 0) return result;

        double alpha = Coefficient(Alpha, 0.2);
        double beta = Coefficient(Beta, 0.3);
        // Price and change have different meanings. With no change observed yet,
        // zero slope keeps a flat input flat from the first bar.
        double level = double.IsFinite(source[0]) ? source[0] : double.NaN;
        double slope = 0;
        result[0] = level;
        for (int i = 1; i < result.Length; ++i)
        {
            // Use the previous input even at a gap or restart. The current
            // price must not move this bar's reference level.
            double previous = source[i - 1];
            if (!double.IsFinite(previous))
            {
                result[i] = level = double.NaN;
                slope = 0;
                continue;
            }

            if (double.IsNaN(level))
                level = previous;
            else
            {
                // Equivalent to alpha * previous + (1 - alpha) * (level + slope).
                // Work with changes to avoid drift on constant series.
                double change = alpha * (previous - level) + (1 - alpha) * slope;
                level += change;
                slope += beta * (change - slope);
                if (!double.IsFinite(level) || !double.IsFinite(slope))
                {
                    level = double.NaN;
                    slope = 0;
                }
            }
            result[i] = level;
        }
        return result;
    }

    private static double Coefficient(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0.1, 0.8) : fallback;
}
