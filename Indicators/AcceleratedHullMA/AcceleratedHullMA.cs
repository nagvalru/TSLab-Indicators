using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Accelerated Hull Moving Average", "Ускоренная средняя Халла")]
[HelperName("Accelerated Hull Moving Average", Language = Constants.En)]
[HelperName("Ускоренная средняя Халла", Language = Constants.Ru)]
[BlockDescription(nameof(AcceleratedHullMA))]
[BlockHelperDescription(nameof(AcceleratedHullMA), Constants.Ru)]
[BlockHelperDescription(nameof(AcceleratedHullMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AcceleratedHullMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AcceleratedHullMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(AcceleratedHullMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(AcceleratedHullMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", EditorMin = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 20;

    // Each HMA(m) smooths 2*WMA(floor(m/2)) - WMA(m) over round(sqrt(m)).
    // Both passes need WMA(n), so compute it once. Two short circular
    // buffers replace all the intermediate full-length series.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        Array.Fill(result, double.NaN);
        int n = Period;
        if (n < 2 || 2L * n >= result.Length) return result;

        int slow = 2 * n;
        int fastWidth = (int)Math.Round(Math.Sqrt(n));
        int slowWidth = (int)Math.Round(Math.Sqrt(slow));
        // Preserve the original window convention: start the longest WMA
        // at index 1. Never fill earlier positions with a later input.
        long first = (long)slow + slowWidth - 1;
        if (first >= result.Length) return result;

        var fastWindow = new double[fastWidth];
        var slowWindow = new double[slowWidth];
        int fastHead = 0, slowHead = 0;
        for (int i = slow; i < result.Length; ++i)
        {
            double middle = Weighted(source, i, n);
            fastWindow[fastHead] = 2 * Weighted(source, i, n / 2) - middle;
            slowWindow[slowHead] = 2 * middle - Weighted(source, i, slow);
            if (++fastHead == fastWidth) fastHead = 0;
            if (++slowHead == slowWidth) slowHead = 0;
            if (i < first) continue;

            double value = 2 * Smooth(fastWindow, fastHead) - Smooth(slowWindow, slowHead);
            if (double.IsFinite(value)) result[i] = value;
        }
        return result;
    }

    // Rebuild each weighted sum in time order. This avoids cumulative
    // error and recovers when a gap has left all contributing windows.
    private static double Weighted(IList<double> source, int end, int length)
    {
        double sum = 0;
        int start = end - length + 1;
        for (int j = 0; j < length; j++)
            sum += (j + 1) * source[start + j];
        return sum / (length * (length + 1.0) / 2);
    }

    // The next position to overwrite holds the oldest observation.
    private static double Smooth(double[] window, int head)
    {
        double sum = 0;
        for (int weight = 1; weight <= window.Length; weight++)
        {
            sum += weight * window[head];
            if (++head == window.Length) head = 0;
        }
        return sum / (window.Length * (window.Length + 1.0) / 2);
    }
}
