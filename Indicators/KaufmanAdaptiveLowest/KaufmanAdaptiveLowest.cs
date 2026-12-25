using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

// Keep the original global type and both input names for existing scripts.
[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-period lowest value", "Минимум за переменный период")]
[HelperName("Variable-period lowest value", Language = Constants.En)]
[HelperName("Минимум за переменный период", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanAdaptiveLowest))]
[BlockHelperDescription(nameof(KaufmanAdaptiveLowest), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanAdaptiveLowest), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "source")]
[Input(1, TemplateTypes.DOUBLE, false, "varPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanAdaptiveLowest : IStreamHandler
{
    [HelperName("Round ties to even", Constants.En)]
    [HelperName("Половины к чётному", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveLowest) + "." + nameof(RoundToEven))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveLowest) + "." + nameof(RoundToEven), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveLowest) + "." + nameof(RoundToEven), Constants.En)]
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
            // A newer equal or lower value rules out earlier higher values.
            // Keep older lows even outside today's window. It can expand again.
            double current = source![i];
            if (!double.IsNaN(current))
            {
                while (size > 0 && source[candidates[size - 1]] >= current)
                    --size;
                candidates[size++] = i;
            }

            // Clamp before casting, even when the period exceeds Int32.MaxValue.
            double p = varPeriod![i];
            int length = !double.IsFinite(p) || p <= 1 ? 1
                : p >= i + 1 ? i + 1 : (int)Math.Round(p, rounding);
            int start = i + 1 - length;

            // Indices and values both increase. The first index in range is
            // the minimum. Return NaN if all values in the window are missing.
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
