using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fractal Efficiency with JMA", "Фрактальная эффективность с JMA")]
[HelperName("Fractal Efficiency with JMA", Language = Constants.En)]
[HelperName("Фрактальная эффективность с JMA", Language = Constants.Ru)]
[BlockDescription(nameof(PFEv2))]
[BlockHelperDescription(nameof(PFEv2), Constants.Ru)]
[BlockHelperDescription(nameof(PFEv2), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PFEv2 : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PFEv2) + "." + nameof(PfePeriod))]
    [BlockHelperDescription(nameof(PFEv2) + "." + nameof(PfePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(PFEv2) + "." + nameof(PfePeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "PfePeriod", NotOptimized = false)]
    public int PfePeriod { get; set; } = 9;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(PFEv2) + "." + nameof(smooth))]
    [BlockHelperDescription(nameof(PFEv2) + "." + nameof(smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(PFEv2) + "." + nameof(smooth), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "smooth", NotOptimized = false)]
    public int smooth { get; set; } = 5;

    // Each time step has unit length. The numerator and denominator
    // cover the same N changes, with direction taken over the full span.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int period = Math.Clamp(PfePeriod, 2, 20);
        int length = Math.Clamp(smooth, 2, 20);
        var result = new double[source.Count];
        int start = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            if (!double.IsFinite(source[i]))
            {
                SmoothRun(result.AsSpan(start, i - start), length);
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Before the first full window and on a round trip, the raw
            // signal is neutral. Carrying the last sign through a flat
            // window would preserve a direction indefinitely.
            if (i - start < period || source[i] == source[i - period]) continue;
            double value = SignedDistance(source, i, period, 1);
            // Scale both coordinates equally if extreme finite prices
            // overflow a difference or the sum of up to 20 lengths.
            if (!double.IsFinite(value))
                value = SignedDistance(source, i, period, 1.0 / 64);
            result[i] = value;
        }
        SmoothRun(result.AsSpan(start), length);
        return result;
    }

    private static double SignedDistance(IList<double> source, int end, int period, double scale)
    {
        double first = source[end - period] * scale, previous = first, path = 0;
        for (int j = end - period + 1; j <= end; ++j)
        {
            double current = source[j] * scale;
            path += Distance(current - previous, scale);
            previous = current;
        }
        if (!double.IsFinite(path)) return double.NaN;
        double direct = Distance(previous - first, period * scale);
        return Math.CopySign(100 * Math.Min(1, direct / path), previous - first);
    }

    private static double Distance(double vertical, double horizontal)
        => Math.Abs(vertical) < 1e154
            ? Math.Sqrt(vertical * vertical + horizontal * horizontal)
            : double.Hypot(vertical, horizontal);

    private static void SmoothRun(Span<double> data, int length)
    {
        // Same initialization and zero phase as JMA. The first length+60
        // samples pass through. The smoothed line may overshoot ±100.
        if (data.Length > length + 60)
            PhaseSmoother.Apply(data, length, phase: 0, seedBars: 0);
    }
}
