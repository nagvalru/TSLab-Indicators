using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Average Direction", "Направление адаптивной средней")]
[HelperName("Adaptive Average Direction", Language = Constants.En)]
[HelperName("Направление адаптивной средней", Language = Constants.Ru)]
[BlockDescription(nameof(AMkASignal))]
[BlockHelperDescription(nameof(AMkASignal), Constants.Ru)]
[BlockHelperDescription(nameof(AMkASignal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMkASignal : IStreamHandler
{
    [HelperName("Efficiency period", Constants.En)]
    [HelperName("Период эффективности", Constants.Ru)]
    [BlockDescription(nameof(AMkASignal) + "." + nameof(PeriodAMA))]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(PeriodAMA), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(PeriodAMA), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20")]
    public int PeriodAMA { get; set; } = 9;

    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(AMkASignal) + "." + nameof(NFast))]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(NFast), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(NFast), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", NumberDecimalDigits = 1)]
    public double NFast { get; set; } = 2;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(AMkASignal) + "." + nameof(NSlow))]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(NSlow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(NSlow), Constants.En)]
    [HandlerParameter(true, "30", Min = "5", Max = "50", Step = "5", EditorMin = "5", EditorMax = "50", NumberDecimalDigits = 1)]
    public double NSlow { get; set; } = 30;

    [HelperName("Smoothing exponent", Constants.En)]
    [HelperName("Степень сглаживания", Constants.Ru)]
    [BlockDescription(nameof(AMkASignal) + "." + nameof(Pow))]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(Pow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(Pow), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "5", Step = "0.5", EditorMin = "1", EditorMax = "5", NumberDecimalDigits = 1)]
    public double Pow { get; set; } = 2;

    [HelperName("Threshold multiplier", Constants.En)]
    [HelperName("Множитель порога", Constants.Ru)]
    [BlockDescription(nameof(AMkASignal) + "." + nameof(dK))]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(dK), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkASignal) + "." + nameof(dK), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "5", Step = "0.5", EditorMin = "1", EditorMax = "5", NumberDecimalDigits = 1)]
    public double dK { get; set; } = 1;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = PeriodAMA;
        double factor = dK;
        if (!(factor >= 1 && factor <= 5))
            throw new ArgumentOutOfRangeException(nameof(dK));

        // AMkA allocates a fresh series per call. Reuse it for the output,
        // keeping the previous unfiltered average for the next comparison.
        var result = new AMkA { PeriodAMA = period, NFast = NFast, NSlow = NSlow, Pow = Pow }.Execute(source);
        var changes = new AdaptiveChangeWindow(period);
        double previous = 0;
        for (int i = 0; i < result.Count; i++)
        {
            double current = result[i];
            double delta = current - previous;
            previous = current;
            result[i] = 0;
            if (i < period + 2)
                continue;

            changes.Add(delta);
            double threshold = changes.Threshold(factor);
            // Preserve the original sign convention even for non-price inputs.
            // A qualifying rise passes through the raw average. A decline
            // produces a negative value only when the average is positive.
            if (delta > threshold)
                result[i] = current;
            else if (delta < -threshold && current > 0)
                result[i] = -current;
        }
        return result;
    }
}
