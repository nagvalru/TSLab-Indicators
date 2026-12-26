using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Leading Indicator", "Опережающий индикатор Элерса")]
[HelperName("Ehlers Leading Indicator", Language = Constants.En)]
[HelperName("Опережающий индикатор Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersLeading))]
[BlockHelperDescription(nameof(EhlersLeading), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersLeading), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersLeading : IStreamHandler
{
    [HelperName("Alpha 1", Constants.En)]
    [HelperName("Альфа 1", Constants.Ru)]
    [BlockDescription(nameof(EhlersLeading) + "." + nameof(Alpha1))]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(Alpha1), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(Alpha1), Constants.En)]
    [HandlerParameter(true, "0.25", Min = "0.01", Max = "1", Step = "0.01", Name = "Alpha1", NotOptimized = false)]
    public double Alpha1 { get; set; } = 0.25;

    [HelperName("Alpha 2", Constants.En)]
    [HelperName("Альфа 2", Constants.Ru)]
    [BlockDescription(nameof(EhlersLeading) + "." + nameof(Alpha2))]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(Alpha2), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(Alpha2), Constants.En)]
    [HandlerParameter(true, "0.33", Min = "0.01", Max = "1", Step = "0.01", Name = "Alpha2", NotOptimized = false)]
    public double Alpha2 { get; set; } = 0.33;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(EhlersLeading) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLeading) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", Name = "SignalLine", NotOptimized = true)]
    public bool SignalLine { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var high = source.HighPrices;
        var low = source.LowPrices;
        var result = new double[source.Bars.Count];
        bool signal = SignalLine;
        double a = Weight(Alpha1, 0.25), b = Weight(Alpha2, 0.33);
        double previous = double.NaN, lead = 0, output = 0;

        for (int i = 0; i < result.Length; ++i)
        {
            double mid = (high[i] + low[i]) / 2;
            if (!double.IsFinite(mid))
            {
                result[i] = previous = double.NaN;
                continue;
            }

            // Both recursive filters start at zero on the first bar of each valid run.
            if (double.IsNaN(previous))
                output = lead = 0;
            else if (signal)
                // The signal smooths the midpoint directly. Neither weight applies.
                output = 0.5 * mid + 0.5 * output;
            else
            {
                // The distance from the midpoint accumulates successive changes
                // with retention 1 - a. Then smooth the adjusted price with weight b.
                lead = 2 * mid + (a - 2) * previous + (1 - a) * lead;
                output = b * lead + (1 - b) * output;
            }

            result[i] = output;
            previous = mid;
        }
        return result;
    }

    private static double Weight(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0.01, 1) : fallback;
}
