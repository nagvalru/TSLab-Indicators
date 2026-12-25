using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

// Keep the original global type and both input names for existing scripts.
[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-period simple moving average", "Простая скользящая средняя с переменным периодом")]
[HelperName("Variable-period simple moving average", Language = Constants.En)]
[HelperName("Простая скользящая средняя с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanAdaptiveSMA))]
[BlockHelperDescription(nameof(KaufmanAdaptiveSMA), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanAdaptiveSMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "source")]
[Input(1, TemplateTypes.DOUBLE, false, "varPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanAdaptiveSMA : IStreamHandler
{
    [HelperName("Round ties to even", Constants.En)]
    [HelperName("Половины к чётному", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveSMA) + "." + nameof(RoundToEven))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveSMA) + "." + nameof(RoundToEven), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveSMA) + "." + nameof(RoundToEven), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool RoundToEven { get; set; }

    public IList<double> Execute(IList<double> source, IList<double> varPeriod)
    {
        int count = Math.Min(source?.Count ?? 0, varPeriod?.Count ?? 0);
        if (count == 0)
            return Array.Empty<double>();

        var result = new double[count];
        var prefix = new (double sum, double correction)[count + 1];
        var rounding = RoundToEven ? MidpointRounding.ToEven : MidpointRounding.AwayFromZero;
        int lastNaN = -1, lastPositive = -1, lastNegative = -1, segmentStart = 0;
        for (int i = 0; i < count; ++i)
        {
            // A new period can bring older bars back. Keep the sum up to every
            // boundary so any window, including a partial first one, costs O(1).
            double value = source![i];
            var (sum, correction) = prefix[i];
            if (!double.IsFinite(value))
            {
                // A gap affects only windows that contain it. Do not poison
                // subsequent sums with NaN or infinity.
                if (double.IsNaN(value)) lastNaN = i;
                else if (value > 0) lastPositive = i;
                else lastNegative = i;
                segmentStart = i + 1;
            }
            else
            {
                double next = sum + value;
                if (double.IsFinite(next))
                {
                    // Neumaier compensation retains small changes on a large base.
                    correction += Math.Abs(sum) >= Math.Abs(value)
                        ? (sum - next) + value : (value - next) + sum;
                    prefix[i + 1] = (next, correction);
                }
                else
                {
                    segmentStart = i;
                    prefix[i + 1] = (value, 0);
                }
            }

            // Clamp before casting, even for a period beyond Int32.MaxValue.
            double p = varPeriod![i];
            int length = !double.IsFinite(p) || p <= 1 ? 1
                : p >= i + 1 ? i + 1 : (int)Math.Round(p, rounding);
            int start = i + 1 - length;
            if (length == 1) result[i] = value;
            else if (lastNaN >= start || (lastPositive >= start && lastNegative >= start))
                result[i] = double.NaN;
            else if (lastPositive >= start) result[i] = double.PositiveInfinity;
            else if (lastNegative >= start) result[i] = double.NegativeInfinity;
            else
            {
                var end = prefix[i + 1];
                var before = start <= segmentStart ? default : prefix[start];
                double total = (end.sum - before.sum) + (end.correction - before.correction);
                result[i] = start < segmentStart || !double.IsFinite(total)
                    ? ScaledMean(source, start, i) : total / length;
            }
        }
        return result;
    }

    // Only needed if a sum of finite inputs overflowed. Scale to [-1, 1]
    // before averaging so the mean of two double.MaxValue inputs is finite.
    private static double ScaledMean(IList<double> values, int first, int last)
    {
        double scale = 0;
        for (int j = first; j <= last; j++)
            scale = Math.Max(scale, Math.Abs(values[j]));
        if (scale == 0) return 0;
        double total = 0;
        for (int j = first; j <= last; j++)
            total += values[j] / scale;
        return total / (last - first + 1) * scale;
    }
}
