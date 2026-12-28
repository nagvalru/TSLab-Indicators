using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Random Walk Index (RWI)", "Индекс случайного блуждания (RWI)")]
[HelperName("Random Walk Index (RWI)", Language = Constants.En)]
[HelperName("Индекс случайного блуждания (RWI)", Language = Constants.Ru)]
[BlockDescription(nameof(RWI))]
[BlockHelperDescription(nameof(RWI), Constants.Ru)]
[BlockHelperDescription(nameof(RWI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RWI : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Maximum period", Constants.En)]
    [HelperName("Максимальный период", Constants.Ru)]
    [BlockDescription(nameof(RWI) + "." + nameof(RWIperiod))]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(RWIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(RWIperiod), Constants.En)]
    [HandlerParameter(true, "20", Min = "3", Max = "40", Step = "1", EditorMin = "3", EditorMax = "40", Name = "RWIperiod", NotOptimized = false)]
    public int RWIperiod { get; set; } = 20;

    [HelperName("Downward movement", Constants.En)]
    [HelperName("Движение вниз", Constants.Ru)]
    [BlockDescription(nameof(RWI) + "." + nameof(Lows))]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(Lows), Constants.Ru)]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(Lows), Constants.En)]
    [HandlerParameter(true, "false", Name = "Lows", NotOptimized = true)]
    public bool Lows { get; set; }

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(RWI) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(RWI) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "3", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "postSmooth", NotOptimized = false)]
    public int postSmooth { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        int period = Math.Clamp(RWIperiod, 3, 40);
        int smoothing = Math.Clamp(postSmooth, 0, 20);
        bool down = Lows;
        var result = new double[bars.Count];
        Span<double> ranges = stackalloc double[period];
        Span<double> extremes = stackalloc double[period];
        Span<double> roots = stackalloc double[period + 1];
        for (int n = 2; n <= period; n++) roots[n] = Math.Sqrt(n);

        int start = 0, count = 0, slot = 0;
        double previous = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            if (bar == null || !double.IsFinite(bar.High) || !double.IsFinite(bar.Low)
                || !double.IsFinite(bar.Close) || bar.Low > bar.High)
            {
                Smooth(result, start, i, smoothing);
                result[i] = double.NaN;
                start = i + 1;
                count = slot = 0;
                continue;
            }

            // A common power-of-two scale cancels in the ratio and leaves
            // room for the sum of up to 40 ranges, even for extreme prices.
            double high = bar.High / 128, low = bar.Low / 128;
            if (count < period)
            {
                result[i] = double.NaN;
                start = i + 1;
            }
            else
            {
                // For n candles the opposite extreme is n-1 bars back.
                // The baseline uses n complete ranges BEFORE this candle.
                int j = slot == 0 ? period - 1 : slot - 1;
                double total = ranges[j], best = 0;
                for (int n = 2; n <= period; n++)
                {
                    double distance = down ? extremes[j] - low : high - extremes[j];
                    j = j == 0 ? period - 1 : j - 1;
                    total += ranges[j];
                    if (total > 0 && distance > 0)
                        best = Math.Max(best, distance * roots[n] / total);
                }
                if (double.IsFinite(best))
                    result[i] = best;
                else
                {
                    Smooth(result, start, i, smoothing);
                    result[i] = double.NaN;
                    start = i + 1;
                }
            }

            ranges[slot] = count == 0 ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
            extremes[slot] = down ? high : low;
            previous = bar.Close / 128;
            if (++slot == period) slot = 0;
            count++;
        }
        Smooth(result, start, result.Length, smoothing);
        return result;
    }

    private static void Smooth(double[] result, int start, int end, int length)
    {
        if (length > 0 && end - start > length + 60)
            PhaseSmoother.Apply(result.AsSpan(start, end - start), length, phase: 0, seedBars: 0);
    }
}
