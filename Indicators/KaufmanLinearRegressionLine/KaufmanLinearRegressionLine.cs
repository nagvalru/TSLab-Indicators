using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators.KaufmanLinearRegressionLine;

[HandlerCategory(HandlerCategories.Indicators)]
[HelperName("Kaufman Linear Regression Line", Language = Constants.En)]
[HelperName("Линия линейной регрессии Kaufman", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanLinearRegressionLine))]
[BlockHelperDescription(nameof(KaufmanLinearRegressionLine), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanLinearRegressionLine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanLinearRegressionLine : IStreamHandler
{
    private const double DeterminantEpsilon = 1e-12;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "5000", Step = "1", Name = "_period", NotOptimized = false)]
    public int _period { get; set; } = 14;

    [HelperName("Forecast Bar", Constants.En)]
    [HelperName("Бар прогноза", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "_forecastBar", NotOptimized = false)]
    public int _forecastBar { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var count = source.Count;
        if (count == 0)
            return Array.Empty<double>();

        var period = Math.Max(2, _period);
        var result = new double[count];
        var warmupCount = Math.Min(period - 1, count);

        for (var bar = 0; bar < warmupCount; bar++)
            result[bar] = source[bar];

        if (count < period)
            return result;

        double sumX = 0.0;
        double sumXX = 0.0;
        var n = (double)period;

        for (var x = 0; x < period; x++)
        {
            sumX += x;
            sumXX += (double)x * x;
        }

        var determinant = sumXX * n - sumX * sumX;

        for (var bar = period - 1; bar < count; bar++)
        {
            double sumY = 0.0;
            double sumXY = 0.0;
            var start = bar - period + 1;

            for (var x = 0; x < period; x++)
            {
                var y = source[start + x];
                sumY += y;
                sumXY += x * y;
            }

            if (Math.Abs(determinant) < DeterminantEpsilon)
            {
                result[bar] = source[bar];
                continue;
            }

            var slope = (sumXY * n - sumX * sumY) / determinant;
            var intercept = (sumY - slope * sumX) / n;
            var forecastX = period - 1 + _forecastBar;
            result[bar] = slope * forecastX + intercept;
        }

        return result;
    }
}
