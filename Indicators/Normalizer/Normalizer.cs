using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Normalizer", "Нормализатор")]
[HelperName("Normalizer", Language = Constants.En)]
[HelperName("Нормализатор", Language = Constants.Ru)]
[BlockDescription(nameof(Normalizer))]
[BlockHelperDescription(nameof(Normalizer), Constants.Ru)]
[BlockHelperDescription(nameof(Normalizer), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Normalizer : IStreamHandler, IOneSourceHandler, IDoubleInputs, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(Normalizer) + "." + nameof(NormalizationPeriod))]
    [BlockHelperDescription(nameof(Normalizer) + "." + nameof(NormalizationPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(Normalizer) + "." + nameof(NormalizationPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30")]
    public int NormalizationPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source) =>
        Calculate(source, NormalizationPeriod, 100);

    // Both scales use the same rolling extrema and midpoint for a flat window.
    internal static IList<double> Calculate(IList<double> source, int period, double scale)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (period is < 1 or > 30)
            throw new ArgumentOutOfRangeException(nameof(NormalizationPeriod));

        var result = new double[source.Count];
        int lastMissing = -1;
        for (int i = 0; i < result.Length; ++i)
        {
            int start = Math.Max(0, i - period + 1);
            double current = source[i];
            if (!double.IsFinite(current))
                lastMissing = i;
            if (lastMissing >= start)
            {
                result[i] = double.NaN;
                continue;
            }

            double low = current, high = current;
            for (int j = start; j < i; ++j)
            {
                double x = source[j];
                if (x < low) low = x;
                if (x > high) high = x;
            }
            if (high == low)
            {
                result[i] = scale * 0.5;
                continue;
            }

            // Opposite finite extremes can overflow on subtraction. Scale both
            // differences equally in that case, leaving tiny ranges untouched.
            double range = high - low;
            double fraction = double.IsInfinity(range)
                ? (current * 0.5 - low * 0.5) / (high * 0.5 - low * 0.5)
                : (current - low) / range;
            result[i] = scale * fraction;
        }
        return result;
    }
}
