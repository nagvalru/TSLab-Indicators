using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Average Decline", "Снижение адаптивной средней")]
[HelperName("Adaptive Average Decline", Language = Constants.En)]
[HelperName("Снижение адаптивной средней", Language = Constants.Ru)]
[BlockDescription(nameof(AMkADown))]
[BlockHelperDescription(nameof(AMkADown), Constants.Ru)]
[BlockHelperDescription(nameof(AMkADown), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMkADown : IStreamHandler
{
    [HelperName("Efficiency period", Constants.En)]
    [HelperName("Период эффективности", Constants.Ru)]
    [BlockDescription(nameof(AMkADown) + "." + nameof(PeriodAMA))]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(PeriodAMA), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(PeriodAMA), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20")]
    public int PeriodAMA { get; set; } = 9;

    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(AMkADown) + "." + nameof(NFast))]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(NFast), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(NFast), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", NumberDecimalDigits = 1)]
    public double NFast { get; set; } = 2;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(AMkADown) + "." + nameof(NSlow))]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(NSlow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(NSlow), Constants.En)]
    [HandlerParameter(true, "30", Min = "5", Max = "50", Step = "5", EditorMin = "5", EditorMax = "50", NumberDecimalDigits = 1)]
    public double NSlow { get; set; } = 30;

    [HelperName("Smoothing exponent", Constants.En)]
    [HelperName("Степень сглаживания", Constants.Ru)]
    [BlockDescription(nameof(AMkADown) + "." + nameof(Pow))]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(Pow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(Pow), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "5", Step = "0.5", EditorMin = "1", EditorMax = "5", NumberDecimalDigits = 1)]
    public double Pow { get; set; } = 2;

    [HelperName("Threshold multiplier", Constants.En)]
    [HelperName("Множитель порога", Constants.Ru)]
    [BlockDescription(nameof(AMkADown) + "." + nameof(dK))]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(dK), Constants.Ru)]
    [BlockHelperDescription(nameof(AMkADown) + "." + nameof(dK), Constants.En)]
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
        var changes = new double[period];
        double previous = 0;
        for (int i = 0; i < result.Count; i++)
        {
            double current = result[i];
            double delta = current - previous;
            previous = current;
            result[i] = 0;
            if (i < period + 2)
                continue;

            // The original treats any zero change as a vacant slot.
            int slot = Array.IndexOf(changes, 0.0);
            if (slot < 0)
            {
                Array.Copy(changes, 1, changes, 0, period - 1);
                slot = period - 1;
            }
            changes[slot] = delta;
            if (delta >= 0)
                continue;

            double mean = 0;
            foreach (double change in changes)
                mean += change;
            mean /= period;
            double sum = 0;
            foreach (double change in changes)
                sum += Math.Pow(change - mean, 2);

            double threshold = factor * (Math.Sqrt(sum) / period);
            if (delta < -threshold)
                result[i] = current;
        }
        return result;
    }
}
