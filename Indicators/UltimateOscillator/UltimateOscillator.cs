using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ultimate Oscillator", "Осциллятор Вильямса за три периода")]
[HelperName("Ultimate Oscillator", Language = Constants.En)]
[HelperName("Осциллятор Вильямса за три периода", Language = Constants.Ru)]
[BlockDescription(nameof(UltimateOscillator))]
[BlockHelperDescription(nameof(UltimateOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(UltimateOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class UltimateOscillator : IStreamHandler
{
    [HelperName("Short period", Constants.En)]
    [HelperName("Короткий период", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(FastPeriod))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(FastPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(FastPeriod), Constants.En)]
    [HandlerParameter(true, "7", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "FastPeriod")]
    public int FastPeriod { get; set; } = 7;

    [HelperName("Short period weight", Constants.En)]
    [HelperName("Вес первой доли", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(FastK))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(FastK), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(FastK), Constants.En)]
    [HandlerParameter(true, "4", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "FastK")]
    public int FastK { get; set; } = 4;

    [HelperName("Medium period", Constants.En)]
    [HelperName("Средний период", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(MiddlePeriod))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(MiddlePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(MiddlePeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "MiddlePeriod")]
    public int MiddlePeriod { get; set; } = 14;

    [HelperName("Medium period weight", Constants.En)]
    [HelperName("Вес второй доли", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(MiddleK))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(MiddleK), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(MiddleK), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "MiddleK")]
    public int MiddleK { get; set; } = 2;

    [HelperName("Long period", Constants.En)]
    [HelperName("Длинный период", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(SlowPeriod))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(SlowPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(SlowPeriod), Constants.En)]
    [HandlerParameter(true, "28", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "SlowPeriod")]
    public int SlowPeriod { get; set; } = 28;

    [HelperName("Long period weight", Constants.En)]
    [HelperName("Вес третьей доли", Constants.Ru)]
    [BlockDescription(nameof(UltimateOscillator) + "." + nameof(SlowK))]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(SlowK), Constants.Ru)]
    [BlockHelperDescription(nameof(UltimateOscillator) + "." + nameof(SlowK), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "SlowK")]
    public int SlowK { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.HighPrices, source.LowPrices, source.ClosePrices,
            FastPeriod, MiddlePeriod, SlowPeriod, FastK, MiddleK, SlowK);
    }

    internal static double[] Calculate(IList<double> highs, IList<double> lows, IList<double> closes,
        int fastPeriod, int middlePeriod, int slowPeriod, int fastK, int middleK, int slowK)
    {
        Check(fastPeriod, 100, nameof(fastPeriod));
        Check(middlePeriod, 100, nameof(middlePeriod));
        Check(slowPeriod, 100, nameof(slowPeriod));
        Check(fastK, 20, nameof(fastK));
        Check(middleK, 20, nameof(middleK));
        Check(slowK, 20, nameof(slowK));
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", "source");

        int longest = Math.Max(fastPeriod, Math.Max(middlePeriod, slowPeriod));
        int totalWeight = fastK + middleK + slowK;
        Span<double> pressure = stackalloc double[longest];
        Span<double> range = stackalloc double[longest];
        var output = new double[closes.Count];
        double previous = double.NaN;
        int filled = 0, slot = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                output[i] = previous = double.NaN;
                filled = slot = 0;
                continue;
            }

            // The first valid close after a gap is the anchor for the next bar.
            if (double.IsNaN(previous))
            {
                previous = close;
                output[i] = double.NaN;
                continue;
            }

            double bottom = Math.Min(low, previous);
            pressure[slot] = close - bottom;
            range[slot] = Math.Max(high, previous) - bottom;
            previous = close;
            if (++slot == longest) slot = 0;
            if (filled < longest) filled++;
            if (filled < longest)
            {
                output[i] = double.NaN;
                continue;
            }

            // One backward pass collects all three ratios of sums. A Wilder ATR
            // would retain older bars and change the denominator. The bounded
            // scan avoids accumulating rounding error as large bars drop out.
            double bp = 0, tr = 0, fast = 0, middle = 0, slow = 0;
            int pos = slot;
            for (int n = 1; n <= longest; n++)
            {
                if (--pos < 0) pos = longest - 1;
                bp += pressure[pos];
                tr += range[pos];
                if (n != fastPeriod && n != middlePeriod && n != slowPeriod) continue;
                // All-zero ranges have no direction. Each period keeps its weight.
                double ratio = tr == 0 ? 0.5 : double.IsFinite(tr) ? bp / tr
                    : ScaledRatio(highs, lows, closes, i, n);
                if (n == fastPeriod) fast = ratio;
                if (n == middlePeriod) middle = ratio;
                if (n == slowPeriod) slow = ratio;
            }
            output[i] = 100 * ((fastK * fast + middleK * middle + slowK * slow) / totalWeight);
        }
        return output;
    }

    private static void Check(int value, int upper, string name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, 1, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, upper, name);
    }

    // Only needed if differences or sums overflow. A common binary scale
    // leaves the ratio unchanged and fits 100 ranges of finite doubles.
    private static double ScaledRatio(IList<double> highs, IList<double> lows,
        IList<double> closes, int end, int period)
    {
        double bp = 0, tr = 0;
        for (int i = end; i > end - period; i--)
        {
            double bottom = Math.Min(lows[i], closes[i - 1]) / 256;
            bp += closes[i] / 256 - bottom;
            tr += Math.Max(highs[i], closes[i - 1]) / 256 - bottom;
        }
        return bp / tr;
    }
}
