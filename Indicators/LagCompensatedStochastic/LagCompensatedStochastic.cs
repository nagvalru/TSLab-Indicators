using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Lag-Compensated Stochastic", "Стохастик с компенсацией запаздывания")]
[HelperName("Lag-Compensated Stochastic", Language = Constants.En)]
[HelperName("Стохастик с компенсацией запаздывания", Language = Constants.Ru)]
[BlockDescription(nameof(LagCompensatedStochastic))]
[BlockHelperDescription(nameof(LagCompensatedStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(LagCompensatedStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LagCompensatedStochastic : IStreamHandler
{
    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(LagCompensatedStochastic) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "Kperiod")]
    public int Kperiod { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(LagCompensatedStochastic) + "." + nameof(Slowing))]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Slowing), Constants.Ru)]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Slowing), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "Slowing")]
    public int Slowing { get; set; } = 3;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(LagCompensatedStochastic) + "." + nameof(Dperiod))]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Dperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(Dperiod), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Dperiod")]
    public int Dperiod { get; set; } = 3;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(LagCompensatedStochastic) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(LagCompensatedStochastic) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "SignalLine")]
    public bool SignalLine { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.HighPrices, source.LowPrices, source.ClosePrices,
            Kperiod, Slowing, Dperiod, SignalLine);
    }

    internal static double[] Calculate(IList<double> highs, IList<double> lows, IList<double> closes,
        int kPeriod, int slowing, int dPeriod, bool signalLine)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(kPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(kPeriod, 10);
        ArgumentOutOfRangeException.ThrowIfLessThan(slowing, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slowing, 10);
        ArgumentOutOfRangeException.ThrowIfLessThan(dPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(dPeriod, 20);
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", "source");

        var output = new double[closes.Count];
        Span<double> highWindow = stackalloc double[kPeriod];
        Span<double> lowWindow = stackalloc double[kPeriod];
        Span<double> raw = stackalloc double[slowing];
        Span<double> main = stackalloc double[signalLine ? dPeriod : 0];
        Span<double> first = stackalloc double[signalLine ? dPeriod : 0];
        int count = 0;
        double ema = 0;
        double decay = (slowing - 1.0) / (slowing + 1.0);
        for (int i = 0; i < output.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                output[i] = double.NaN;
                count = 0;
                continue;
            }

            // After a gap, every window and the EMA start with the first valid bar.
            int slot = count % kPeriod;
            highWindow[slot] = high;
            lowWindow[slot] = low;
            count++;
            int length = Math.Min(count, kPeriod);
            for (int j = 0; j < length; j++)
            {
                high = double.MaxNative(high, highWindow[j]);
                low = double.MinNative(low, lowWindow[j]);
            }

            double width = high - low;
            double position = width == 0 ? 50 : double.IsInfinity(width)
                ? 100 * ((close * 0.5 - low * 0.5) / (high * 0.5 - low * 0.5))
                : 100 * ((close - low) / width);

            // The main line uses SMA then EMA. Only the signal uses two SMAs.
            // Lag compensation can legitimately take either line outside 0..100.
            double average = Mean(raw, count, position);
            ema = count == 1 ? average : average + decay * (ema - average);
            double value = average + (average - ema);
            if (signalLine)
            {
                double smooth = Mean(main, count, value);
                value = smooth + (smooth - Mean(first, count, smooth));
            }
            output[i] = value;
        }
        return output;
    }

    private static double Mean(Span<double> window, int count, double value)
    {
        window[(count - 1) % window.Length] = value;
        int n = Math.Min(count, window.Length);
        // Recompute the short mean relative to the newest sample. This avoids
        // accumulated drift and reproduces a constant window exactly.
        double sum = 0;
        for (int j = 0; j < n; j++)
            sum += window[j] - value;
        return value + sum / n;
    }
}
