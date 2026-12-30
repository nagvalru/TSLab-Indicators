using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Slow Stochastic", "Медленный стохастик")]
[HelperName("Slow Stochastic", Language = Constants.En)]
[HelperName("Медленный стохастик", Language = Constants.Ru)]
[BlockDescription(nameof(SlowStochastic))]
[BlockHelperDescription(nameof(SlowStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(SlowStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SlowStochastic : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(SlowStochastic) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(SlowStochastic) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(SlowStochastic) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Kperiod")]
    public int Kperiod { get; set; } = 14;

    [HelperName("%D line", Constants.En)]
    [HelperName("Линия %D", Constants.Ru)]
    [BlockDescription(nameof(SlowStochastic) + "." + nameof(D))]
    [BlockHelperDescription(nameof(SlowStochastic) + "." + nameof(D), Constants.Ru)]
    [BlockHelperDescription(nameof(SlowStochastic) + "." + nameof(D), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "D")]
    public bool D { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.HighPrices, source.LowPrices, source.ClosePrices, Kperiod, D);
    }

    internal static double[] Calculate(IList<double> highs, IList<double> lows,
        IList<double> closes, int period, bool signal, bool fastK = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(period, 20);
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", "source");

        var output = new double[closes.Count];
        Span<double> windowHighs = stackalloc double[period];
        Span<double> windowLows = stackalloc double[period];
        int slot = 0, length = 0;
        var first = new Average3();
        var second = new Average3();
        for (int i = 0; i < output.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                output[i] = double.NaN;
                slot = length = 0;
                first = second = default;
                continue;
            }

            // Only populated slots participate during warm-up or after a data gap.
            windowHighs[slot] = high;
            windowLows[slot] = low;
            if (++slot == period) slot = 0;
            length = Math.Min(period, length + 1);
            for (int j = 0; j < length; j++)
            {
                high = double.MaxNative(high, windowHighs[j]);
                low = double.MinNative(low, windowLows[j]);
            }

            // A flat range has no direction. Use its neutral midpoint before either SMA.
            double width = high - low;
            double raw = width == 0 ? 50 : double.IsInfinity(width)
                ? 100 * ((close * 0.5 - low * 0.5) / (high * 0.5 - low * 0.5))
                : 100 * ((close - low) / width);
            // The fast oscillator uses this same scale before either three-bar average.
            if (fastK)
            {
                output[i] = raw;
                continue;
            }
            double slowK = first.Add(raw);
            output[i] = signal ? second.Add(slowK) : slowK;
        }
        return output;
    }

    // Recompute each three-term mean to avoid accumulating rounding errors over time.
    private struct Average3
    {
        private int count;
        private double previous, older;

        public double Add(double value)
        {
            if (count < 3) count++;
            double mean = (older + previous + value) / count;
            older = previous;
            previous = value;
            return mean;
        }
    }
}
