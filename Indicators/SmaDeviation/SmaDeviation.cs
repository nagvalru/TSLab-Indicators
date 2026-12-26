using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Deviation from the Simple Moving Average", "Отклонение от простой скользящей средней")]
[HelperName("Deviation from the Simple Moving Average", Language = Constants.En)]
[HelperName("Отклонение от простой скользящей средней", Language = Constants.Ru)]
[BlockDescription(nameof(SmaDeviation))]
[BlockHelperDescription(nameof(SmaDeviation), Constants.Ru)]
[BlockHelperDescription(nameof(SmaDeviation), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SmaDeviation : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("SMA period", Constants.En)]
    [HelperName("Период SMA", Constants.Ru)]
    [BlockDescription(nameof(SmaDeviation) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(SmaDeviation) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SmaDeviation) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "MaPeriod", NotOptimized = false)]
    public int MaPeriod { get; set; } = 20;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        int period = Math.Clamp(MaPeriod, 1, 50);

        // Each call owns its window. Two inputs with the same period must
        // never reuse one another's average. Before the window fills, TSLab
        // averages all available bars, including the current one.
        Span<double> window = stackalloc double[50];
        int next = 0, missing = 0;
        for (int i = 0; i < result.Length; i++)
        {
            if (i >= period && !double.IsFinite(window[next])) missing--;
            double current = window[next] = source[i];
            if (!double.IsFinite(current)) missing++;
            if (++next == period) next = 0;
            if (missing > 0)
            {
                result[i] = double.NaN;
                continue;
            }

            // x - mean(y) = mean(x - y). Summing the small differences
            // avoids subtracting two rounded price levels and keeps a flat
            // series exactly at zero. No error carries into later windows.
            int count = Math.Min(i + 1, period);
            double sum = 0;
            for (int j = 0; j < count; j++) sum += current - window[j];
            if (double.IsFinite(sum))
            {
                result[i] = sum / count;
                continue;
            }

            // Even the difference between two finite doubles can overflow.
            // Scaling by a power of two leaves room for 50 such differences.
            sum = 0;
            for (int j = 0; j < count; j++) sum += current / 128 - window[j] / 128;
            double deviation = sum / count * 128;
            result[i] = double.IsFinite(deviation) ? deviation : double.NaN;
        }
        return result;
    }
}
