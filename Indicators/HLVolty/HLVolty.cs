using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("High-Low Range (%)", "Размах свечей в процентах")]
[HelperName("High-Low Range (%)", Language = Constants.En)]
[HelperName("Размах свечей в процентах", Language = Constants.Ru)]
[BlockDescription(nameof(HLVolty))]
[BlockHelperDescription(nameof(HLVolty), Constants.Ru)]
[BlockHelperDescription(nameof(HLVolty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class HLVolty : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(HLVolty) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(HLVolty) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(HLVolty) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "9", Max = "30", Step = "1", EditorMin = "1")]
    public int Period { get; set; } = 14;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(HLVolty) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(HLVolty) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(HLVolty) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "15", Step = "1", EditorMin = "0", EditorMax = "15")]
    public int Smooth { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, smooth = Smooth;
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(Period));
        if (smooth is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(Smooth));
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();

        var result = new double[bars.Count];
        double weight = 2.0 / (period + 1.0);
        double mean = double.NaN;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            if (bar == null || !double.IsFinite(bar.High) || !double.IsFinite(bar.Low) || bar.High < bar.Low)
            {
                result[i] = mean = double.NaN;
                continue;
            }

            // Half ranges keep both high - low and high + low representable
            // even near the limits of double. Use the same scale for the divisor.
            double high = bar.High, low = bar.Low;
            double range = high * 0.5 - low * 0.5;
            // As in the built-in EMA, seed on the first valid bar after a gap.
            mean = period == 1 || double.IsNaN(mean) ? range : mean + weight * (range - mean);
            double midpoint = high * 0.5 + low * 0.5;
            // A zero midpoint invalidates the percentage but not the range EMA.
            result[i] = midpoint == 0 ? double.NaN : 200.0 * (mean / midpoint);
        }

        // Phase is fixed by the original formula. Filter percentages, not prices.
        return smooth == 0 ? result : new JMA { Length = smooth, Phase = 100 }.Execute(result);
    }
}
