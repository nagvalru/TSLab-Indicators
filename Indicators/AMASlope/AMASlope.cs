using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Moving Average Slope", "Наклон адаптивной средней")]
[HelperName("Adaptive Moving Average Slope", Language = Constants.En)]
[HelperName("Наклон адаптивной средней", Language = Constants.Ru)]
[BlockDescription(nameof(AMASlope))]
[BlockHelperDescription(nameof(AMASlope), Constants.Ru)]
[BlockHelperDescription(nameof(AMASlope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMASlope : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Efficiency period", Constants.En)]
    [HelperName("Период эффективности", Constants.Ru)]
    [BlockDescription(nameof(AMASlope) + "." + nameof(AMAPeriod))]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(AMAPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(AMAPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", Name = "AMAPeriod", NotOptimized = false)]
    public int AMAPeriod { get; set; } = 20;

    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(AMASlope) + "." + nameof(nfast))]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(nfast), Constants.Ru)]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(nfast), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "10", Step = "1", Name = "nfast", NotOptimized = false)]
    public int nfast { get; set; } = 2;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(AMASlope) + "." + nameof(nslow))]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(nslow), Constants.Ru)]
    [BlockHelperDescription(nameof(AMASlope) + "." + nameof(nslow), Constants.En)]
    [HandlerParameter(true, "30", Min = "1", Max = "50", Step = "1", Name = "nslow", NotOptimized = false)]
    public int nslow { get; set; } = 30;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        int period = Math.Max(1, AMAPeriod);
        // Keep the warm-up prefix identical even for very short histories.
        if (result.Length - 2 <= period) return result;

        double fast = 2.0 / (Math.Max(1, nfast) + 1.0);
        double slow = 2.0 / (Math.Max(1, nslow) + 1.0);
        double average = source[0];
        for (int i = period + 2; i < result.Length; ++i)
        {
            // Sum newest to oldest, including the original small offset.
            // A rolling sum would change rounding and recovery after missing data.
            double distance = 1e-9;
            for (int j = i; j > i - period; --j)
                distance += Math.Abs(source[j] - source[j - 1]);

            double efficiency = Math.Abs(source[i] - source[i - period]) / distance;
            double rate = slow + efficiency * (fast - slow);
            double updated = average + Math.Pow(rate, 2.0) * (source[i] - average);
            // Subtract after updating so the slope reflects the rounded average.
            result[i] = updated - average;
            average = updated;
        }
        return result;
    }
}
