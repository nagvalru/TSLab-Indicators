using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Directional Efficiency", "Направленность движения")]
[HelperName("Directional Efficiency", Language = Constants.En)]
[HelperName("Направленность движения", Language = Constants.Ru)]
[BlockDescription(nameof(PFE))]
[BlockHelperDescription(nameof(PFE), Constants.Ru)]
[BlockHelperDescription(nameof(PFE), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PFE : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PFE) + "." + nameof(PfePeriod))]
    [BlockHelperDescription(nameof(PFE) + "." + nameof(PfePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(PFE) + "." + nameof(PfePeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "PfePeriod", NotOptimized = false)]
    public int PfePeriod { get; set; } = 9;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(PFE) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(PFE) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(PFE) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "MaPeriod", NotOptimized = false)]
    public int MaPeriod { get; set; } = 5;

    // Signed displacement divided by total absolute movement. The measure
    // uses price changes only, without a geometric time component.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int period = Math.Clamp(PfePeriod, 2, 20);
        double alpha = 2.0 / (Math.Clamp(MaPeriod, 2, 20) + 1);
        var result = new double[source.Count];
        double average = 0;
        int start = 0;
        for (int i = 0; i < result.Length; i++)
        {
            if (!double.IsFinite(source[i]))
            {
                result[i] = double.NaN;
                start = i + 1;
                average = 0;
                continue;
            }

            // N changes need N+1 samples. Restart after a gap with the
            // same zero seed and N warm-up bars as at the start of the series.
            if (i - start < period) continue;
            double ratio = Efficiency(source, i - period, i, 1);
            // Finite inputs of opposite sign can still overflow a difference
            // or the sum. A power-of-two scale cancels from the ratio.
            if (!double.IsFinite(ratio))
                ratio = Efficiency(source, i - period, i, 1.0 / 64);
            average += alpha * (ratio - average);
            result[i] = average;
        }
        return result;
    }

    private static double Efficiency(IList<double> source, int first, int end, double scale)
    {
        // Recompute the short path to avoid any rolling residue after a
        // large move leaves the window. An epsilon would distort tiny moves.
        double initial = source[first] * scale, previous = initial, path = 0;
        for (int j = first + 1; j <= end; ++j)
        {
            double current = source[j] * scale;
            path += Math.Abs(current - previous);
            previous = current;
        }
        if (!double.IsFinite(path)) return double.NaN;
        return path == 0 ? 0 : Math.Clamp((previous - initial) / path, -1, 1);
    }
}
