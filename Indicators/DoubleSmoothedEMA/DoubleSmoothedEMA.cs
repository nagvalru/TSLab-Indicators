using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double-Smoothed EMA", "EMA с двойным сглаживанием")]
[HelperName("Double-Smoothed EMA", Language = Constants.En)]
[HelperName("EMA с двойным сглаживанием", Language = Constants.Ru)]
[BlockDescription(nameof(DoubleSmoothedEMA))]
[BlockHelperDescription(nameof(DoubleSmoothedEMA), Constants.Ru)]
[BlockHelperDescription(nameof(DoubleSmoothedEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DoubleSmoothedEMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(DoubleSmoothedEMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(DoubleSmoothedEMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleSmoothedEMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "50", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Period, 1, 50);
        // Keep the square root fractional. Both stages use the same coefficient.
        double alpha = 2 / (1 + Math.Sqrt(period));
        var result = new double[source.Count];
        double first = double.NaN, second = double.NaN;
        for (int i = 0; i < result.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = first = second = double.NaN;
                continue;
            }

            // Seed both stages with the first price, including after a gap.
            // At period one, pass the input through without subtracting large values.
            if (period == 1 || double.IsNaN(first))
                first = second = value;
            else
            {
                first = Smooth(first, value, alpha);
                second = Smooth(second, first, alpha);
            }
            result[i] = second;
        }
        return result;
    }

    private static double Smooth(double previous, double value, double alpha)
    {
        // Finite prices of opposite signs can overflow on subtraction.
        double delta = value - previous;
        return double.IsInfinity(delta)
            ? (1 - alpha) * previous + alpha * value
            : previous + alpha * delta;
    }
}
