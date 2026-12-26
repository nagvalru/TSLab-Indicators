using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double-Smoothed DEMA (JsMA)", "Дважды сглаженная DEMA (JsMA)")]
[HelperName("Double-Smoothed DEMA (JsMA)", Language = Constants.En)]
[HelperName("Дважды сглаженная DEMA (JsMA)", Language = Constants.Ru)]
[BlockDescription(nameof(JsMA))]
[BlockHelperDescription(nameof(JsMA), Constants.Ru)]
[BlockHelperDescription(nameof(JsMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class JsMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(JsMA) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(JsMA) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(JsMA) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "15", Min = "5", Max = "50", Step = "1", EditorMin = "5", EditorMax = "50", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var output = new double[source.Count];
        double span = 0.45 * (Math.Clamp(Length, 5, 50) - 1);
        double b = span / (span + 2.0);
        double a = 1 - b;
        double a2 = a * a, b2 = b * b;
        double mean = 0, correction = 0, speed = 0, line = 0;
        bool started = false;

        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                started = false;
                output[i] = double.NaN;
                continue;
            }

            if (!started)
            {
                // Initial price is a level, not a price change.
                mean = line = price;
                correction = speed = 0;
                started = true;
            }
            else
            {
                // mean + correction equals DEMA with smoothing factor a.
                mean += a * (price - mean);
                correction = a * (price - mean) + b * correction;

                // This recurrence applies two more EMAs to that DEMA.
                speed = a2 * (mean + correction - line) + b2 * speed;
                line += speed;
            }
            output[i] = line;
        }
        return output;
    }
}
