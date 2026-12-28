using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fractal Efficiency with EMA", "Фрактальная эффективность с EMA")]
[HelperName("Fractal Efficiency with EMA", Language = Constants.En)]
[HelperName("Фрактальная эффективность с EMA", Language = Constants.Ru)]
[BlockDescription(nameof(PFEv3))]
[BlockHelperDescription(nameof(PFEv3), Constants.Ru)]
[BlockHelperDescription(nameof(PFEv3), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PFEv3 : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PFEv3) + "." + nameof(PfePeriod))]
    [BlockHelperDescription(nameof(PFEv3) + "." + nameof(PfePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(PFEv3) + "." + nameof(PfePeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "PfePeriod", NotOptimized = false)]
    public int PfePeriod { get; set; } = 9;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(PFEv3) + "." + nameof(smooth))]
    [BlockHelperDescription(nameof(PFEv3) + "." + nameof(smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(PFEv3) + "." + nameof(smooth), Constants.En)]
    [HandlerParameter(true, "5", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "smooth", NotOptimized = false)]
    public int smooth { get; set; } = 5;

    // Price and time form a polyline. Each horizontal step is one bar.
    // Quantization applies to the signed score, never to the EMA state.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int period = Math.Clamp(PfePeriod, 2, 20);
        double alpha = 2.0 / (Math.Clamp(smooth, 2, 20) + 1);
        var result = new double[source.Count];
        double ema = 0;
        int start = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double current = source[i];
            if (!double.IsFinite(current))
            {
                result[i] = double.NaN;
                start = i + 1;
                ema = 0;
                continue;
            }
            if (i - start < period) continue;

            // Equal endpoints contribute zero. A horizontal path has
            // nonzero length but does not indicate a price decline.
            double score = 0;
            if (current != source[i - period])
            {
                score = SignedScore(source, i, period, 1);
                // Opposite extreme doubles can overflow a difference,
                // or the sum. Scaling both axes preserves the ratio.
                if (!double.IsFinite(score))
                    score = SignedScore(source, i, period, 1.0 / 64);
            }
            ema += alpha * (Math.Round(score, MidpointRounding.ToEven) - ema);
            result[i] = ema;
        }
        return result;
    }

    private static double SignedScore(IList<double> source, int end, int period, double scale)
    {
        double last = source[end] * scale, next = last, path = 0;
        for (int j = end - 1; j >= end - period; --j)
        {
            double previous = source[j] * scale;
            path += Distance(next - previous, scale);
            next = previous;
        }
        if (!double.IsFinite(path)) return double.NaN;
        double move = last - next;
        return Math.CopySign(100 * (Distance(move, period * scale) / path), move);
    }

    private static double Distance(double vertical, double horizontal)
        => Math.Abs(vertical) < 1e154
            ? Math.Sqrt(vertical * vertical + horizontal * horizontal)
            : double.Hypot(vertical, horizontal);
}
