using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Momentum in ATR Units", "Моментум в единицах ATR")]
[HelperName("Momentum in ATR Units", Language = Constants.En)]
[HelperName("Моментум в единицах ATR", Language = Constants.Ru)]
[BlockDescription(nameof(RSRank))]
[BlockHelperDescription(nameof(RSRank), Constants.Ru)]
[BlockHelperDescription(nameof(RSRank), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RSRank : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(RSRank) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "AtrPeriod", NotOptimized = false)]
    public int AtrPeriod { get; set; } = 10;

    [HelperName("Long period", Constants.En)]
    [HelperName("Длинный период", Constants.Ru)]
    [BlockDescription(nameof(RSRank) + "." + nameof(LongTermPeriod))]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(LongTermPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(LongTermPeriod), Constants.En)]
    [HandlerParameter(true, "100", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "LongTermPeriod", NotOptimized = false)]
    public int LongTermPeriod { get; set; } = 100;

    [HelperName("Short period", Constants.En)]
    [HelperName("Короткий период", Constants.Ru)]
    [BlockDescription(nameof(RSRank) + "." + nameof(ShortTermPeriod))]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(ShortTermPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(ShortTermPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "ShortTermPeriod", NotOptimized = false)]
    public int ShortTermPeriod { get; set; } = 15;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(RSRank) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(RSRank) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", EditorMin = "0", EditorMax = "10", Name = "postSmooth", NotOptimized = false)]
    public int postSmooth { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        int period = Math.Clamp(AtrPeriod, 1, 100);
        int longer = Math.Clamp(LongTermPeriod, 1, 100);
        int shorter = Math.Clamp(ShortTermPeriod, 1, 30);
        int lookback = Math.Max(longer, shorter);
        int smoothing = Math.Clamp(postSmooth, 0, 10);
        var result = new double[bars.Count];
        int count = 0, start = 0;
        double previous = 0, atr = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            double close = bar.Close, high = bar.High, low = bar.Low;
            double range = count == 0 ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
            if (!double.IsFinite(range) || high < low || !double.IsFinite(close))
            {
                Smooth(result, start, i, smoothing);
                result[i] = double.NaN;
                count = 0;
                start = i + 1;
                atr = 0;
                continue;
            }

            // Match TSLab ATR (old): include the first high-low range and
            // average all ranges through index Period, then use Wilder's update.
            previous = close;
            int n = count <= period ? count + 1 : period;
            double total = atr * (n - 1) + range;
            atr = double.IsFinite(total) ? total / n : atr + (range - atr) / n;

            // Both historical closes must be available within the same
            // uninterrupted series. Never seed earlier bars from a later one.
            if (count++ < lookback)
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            double a = bars[i - longer].Close, b = bars[i - shorter].Close;
            double move = (close - a) + (close - b);
            double value = atr == 0 ? 0 : double.IsFinite(move)
                ? move * 0.5 / atr
                : ((close * 0.5 - a * 0.5) + (close * 0.5 - b * 0.5)) / atr;
            if (double.IsFinite(value))
                result[i] = value;
            else
            {
                Smooth(result, start, i, smoothing);
                result[i] = double.NaN;
                start = i + 1;
            }
        }
        Smooth(result, start, result.Length, smoothing);
        return result;
    }

    // Only valid samples initialize JMA. The first Length + 60 pass through.
    private static void Smooth(double[] result, int start, int end, int length)
    {
        if (length > 0 && end - start > length + 60)
            PhaseSmoother.Apply(result.AsSpan(start, end - start), length, phase: 100, seedBars: 0);
    }
}
