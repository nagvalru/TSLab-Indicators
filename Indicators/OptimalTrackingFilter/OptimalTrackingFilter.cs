using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Optimal Tracking Filter", "Оптимальный следящий фильтр Элерса")]
[HelperName("Optimal Tracking Filter", Language = Constants.En)]
[HelperName("Оптимальный следящий фильтр Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(OptimalTrackingFilter))]
[BlockHelperDescription(nameof(OptimalTrackingFilter), Constants.Ru)]
[BlockHelperDescription(nameof(OptimalTrackingFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class OptimalTrackingFilter : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(OptimalTrackingFilter) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(OptimalTrackingFilter) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(OptimalTrackingFilter) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "12", Min = "5", Max = "40", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 12;

    [HelperName("Slowing period", Constants.En)]
    [HelperName("Период замедления", Constants.Ru)]
    [BlockDescription(nameof(OptimalTrackingFilter) + "." + nameof(SlowingPeriod))]
    [BlockHelperDescription(nameof(OptimalTrackingFilter) + "." + nameof(SlowingPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(OptimalTrackingFilter) + "." + nameof(SlowingPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "1", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "SlowingPeriod", NotOptimized = false)]
    public int SlowingPeriod { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var line = new double[bars.Count];
        double alpha = 2.0 / (Math.Clamp(Period, 5, 40) + 1);
        int length = Math.Clamp(SlowingPeriod, 1, 20);
        Span<double> highs = stackalloc double[length];
        Span<double> lows = stackalloc double[length];
        int used = 0, slot = 0;
        double previous = 0, movement = 0, noise = 0;
        for (int i = 0; i < line.Length; i++)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low;
            if (!double.IsFinite(high) || !double.IsFinite(low) || high < low)
            {
                line[i] = double.NaN;
                used = slot = 0;
                continue;
            }

            // Slowing replaces both ends of the bar by the extremes of the trailing window.
            highs[slot] = high;
            lows[slot] = low;
            if (++slot == length) slot = 0;
            if (used < length) used++;
            if (length > 1)
            {
                for (int j = 0; j < used; j++)
                {
                    high = Math.Max(high, highs[j]);
                    low = Math.Min(low, lows[j]);
                }
            }

            double mid = high * 0.5 + low * 0.5;
            double radius = high * 0.5 - low * 0.5;
            if (i == 0 || double.IsNaN(line[i - 1]))
            {
                line[i] = previous = mid;
                movement = 0;
                noise = radius;
                continue;
            }

            double delta = mid - previous;
            movement = (1 - alpha) * movement + (double.IsFinite(delta)
                ? alpha * delta : alpha * mid - alpha * previous);
            noise = (1 - alpha) * noise + alpha * radius;
            previous = mid;

            // With zero spread the observed midpoint is the price, even after a jump.
            double gain = Gain(Math.Abs(movement), noise);
            double last = line[i - 1], change = mid - last;
            line[i] = gain == 1 ? mid : double.IsFinite(change)
                ? last + gain * change : (1 - gain) * last + gain * mid;
        }
        return line;
    }

    private static double Gain(double move, double noise)
    {
        // Rationalize (lambda * sqrt(lambda^2 + 16) - lambda^2) / 8.
        // Divide by the larger term before squaring to avoid overflow and cancellation.
        if (noise == 0) return 1;
        if (move >= noise)
        {
            double ratio = 4 * (noise / move);
            return 2 / (1 + Math.Sqrt(1 + ratio * ratio));
        }
        double x = move / noise;
        return 2 * x / (x + Math.Sqrt(16 + x * x));
    }
}
