using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

// Keep the original global type and both input names for existing scripts.
[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-period highest value", "Максимум за переменный период")]
[HelperName("Variable-period highest value", Language = Constants.En)]
[HelperName("Максимум за переменный период", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanAdaptiveHighest))]
[BlockHelperDescription(nameof(KaufmanAdaptiveHighest), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanAdaptiveHighest), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "source")]
[Input(1, TemplateTypes.DOUBLE, false, "varPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanAdaptiveHighest : IStreamHandler
{
    [HelperName("Round ties to even", Constants.En)]
    [HelperName("Половины к чётному", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveHighest) + "." + nameof(RoundToEven))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveHighest) + "." + nameof(RoundToEven), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveHighest) + "." + nameof(RoundToEven), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool RoundToEven { get; set; }

    public IList<double> Execute(IList<double> source, IList<double> varPeriod)
    {
        int count = Math.Min(source?.Count ?? 0, varPeriod?.Count ?? 0);
        if (count == 0)
            return Array.Empty<double>();

        var result = new double[count];
        var candidates = new int[count];
        int size = 0;
        var rounding = RoundToEven ? MidpointRounding.ToEven : MidpointRounding.AwayFromZero;
        for (int i = 0; i < count; ++i)
        {
            // A newer equal or higher value outlives every smaller predecessor.
            // Keep older peaks even outside today's window. It can expand again.
            double current = source![i];
            if (!double.IsNaN(current))
            {
                while (size > 0 && source[candidates[size - 1]] <= current)
                    --size;
                candidates[size++] = i;
            }

            // Clamp before casting, even when the period exceeds Int32.MaxValue.
            double p = varPeriod![i];
            int length = !double.IsFinite(p) || p <= 1 ? 1
                : p >= i + 1 ? i + 1 : (int)Math.Round(p, rounding);
            int start = i + 1 - length;

            // Indices increase, values decrease. The first index in range is
            // the maximum. A window containing only missing values has no peak.
            int left = 0, right = size;
            while (left < right)
            {
                int middle = left + ((right - left) >> 1);
                if (candidates[middle] < start)
                    left = middle + 1;
                else
                    right = middle;
            }
            result[i] = left == size ? double.NaN : source[candidates[left]];
        }
        return result;
    }
}
