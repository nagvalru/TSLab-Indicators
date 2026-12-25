using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators.KaufmanLinearRegressionLine;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Kaufman Linear Regression Line", "Линия линейной регрессии Kaufman")]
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
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "5000", Step = "1", Name = "_period", NotOptimized = false)]
    public int _period { get; set; } = 14;

    [HelperName("Offset (bars)", Constants.En)]
    [HelperName("Смещение в барах", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "_forecastBar", NotOptimized = false)]
    public int _forecastBar { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        int count = source.Count;
        if (count == 0) return Array.Empty<double>();

        int period = Math.Max(2, _period);
        double n = period;
        double center = (n - 1) / 2;
        double sumSquares = n * (n * n - 1) / 12;
        // The fit uses x = 0 .. n-1. Only its evaluation point moves, never the input window.
        double distance = center + _forecastBar;
        var result = new double[count];
        int valid = 0;
        double origin = 0, sum = 0, moment = 0;
        for (int bar = 0; bar < count; bar++)
        {
            double value = source[bar];
            valid = double.IsFinite(value) ? valid + 1 : 0;
            if (bar < period - 1)
            {
                result[bar] = value; // Preserve the original warm-up for short histories.
                continue;
            }

            // A non-finite value invalidates just the windows that contain it.
            if (valid < period)
            {
                result[bar] = double.NaN;
                continue;
            }

            int first = bar - period + 1;
            if (valid % period == 0)
            {
                // Rebuild every n shifts, also on the first complete window after a gap.
                // Center prices around a nearby value to keep small changes in a high-priced series.
                origin = source[first];
                sum = moment = 0;
                for (int j = 0; j < period; j++)
                {
                    double y = source[first + j] - origin;
                    sum += y;
                    moment += (j - center) * y;
                }
            }
            else
            {
                // Each retained x loses one. Shift its weight using the OLD sum before updating it.
                double leaving = source[first - 1] - origin;
                double entering = value - origin;
                moment += (center + 1) * leaving + center * entering - sum;
                sum += entering - leaving;
            }

            double slope = moment / sumSquares;
            result[bar] = origin + (sum / n + slope * distance);
        }
        return result;
    }
}
