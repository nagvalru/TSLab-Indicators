using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Anchored Momentum", "Моментум с опорной средней")]
[HelperName("Anchored Momentum", Language = Constants.En)]
[HelperName("Моментум с опорной средней", Language = Constants.Ru)]
[BlockDescription(nameof(MomentumAnchored))]
[BlockHelperDescription(nameof(MomentumAnchored), Constants.Ru)]
[BlockHelperDescription(nameof(MomentumAnchored), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MomentumAnchored : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Momentum period", Constants.En)]
    [HelperName("Период моментума", Constants.Ru)]
    [BlockDescription(nameof(MomentumAnchored) + "." + nameof(MomPeriod))]
    [BlockHelperDescription(nameof(MomentumAnchored) + "." + nameof(MomPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumAnchored) + "." + nameof(MomPeriod), Constants.En)]
    [HandlerParameter(true, "11", Min = "8", Max = "20", Step = "1", EditorMin = "8", EditorMax = "20", Name = "MomPeriod", NotOptimized = false)]
    public int MomPeriod { get; set; } = 11;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(MomentumAnchored) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(MomentumAnchored) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(MomentumAnchored) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "6", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "Smooth", NotOptimized = false)]
    public int Smooth { get; set; } = 6;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();

        // The middle bar of the trailing window is MomPeriod bars behind the current bar.
        int width = 2 * Math.Clamp(MomPeriod, 8, 20) + 1;
        int smoothing = Math.Clamp(Smooth, 0, 20);
        double alpha = 2.0 / (smoothing + 1);
        var result = new double[source.Count];
        double sum = 0, correction = 0, ema = 0;
        int valid = 0, equal = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                valid = equal = 0;
                sum = correction = 0;
                result[i] = double.NaN;
                continue;
            }

            ema = valid == 0 || smoothing <= 1 ? x : ema + alpha * (x - ema);
            equal = valid > 0 && x == source[i - 1] ? equal + 1 : 1;
            if (valid == width)
                Add(-source[i - width], ref sum, ref correction);
            else
                ++valid;
            Add(x, ref sum, ref correction);
            if (valid < width)
            {
                result[i] = double.NaN;
                continue;
            }

            double basis = equal >= width ? x : (sum + correction) / width;
            double change = basis == 0 ? double.NaN : 100 * ((ema - basis) / basis);
            result[i] = double.IsFinite(change) ? change : double.NaN;
        }
        return result;
    }

    // Compensate for roundoff as large values enter and leave the rolling sum.
    private static void Add(double x, ref double sum, ref double correction)
    {
        double next = sum + x;
        correction += Math.Abs(sum) >= Math.Abs(x) ? (sum - next) + x : (x - next) + sum;
        sum = next;
    }
}
