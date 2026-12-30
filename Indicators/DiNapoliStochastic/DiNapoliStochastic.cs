using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("DiNapoli Stochastic", "Стохастик ДиНаполи")]
[HelperName("DiNapoli Stochastic", Language = Constants.En)]
[HelperName("Стохастик ДиНаполи", Language = Constants.Ru)]
[BlockDescription(nameof(DiNapoliStochastic))]
[BlockHelperDescription(nameof(DiNapoliStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(DiNapoliStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DiNapoliStochastic : IStreamHandler
{
    [HelperName("Range period", Constants.En)]
    [HelperName("Период диапазона", Constants.Ru)]
    [BlockDescription(nameof(DiNapoliStochastic) + "." + nameof(FastK))]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(FastK), Constants.Ru)]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(FastK), Constants.En)]
    [HandlerParameter(true, "8", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "FastK")]
    public int FastK { get; set; } = 8;

    [HelperName("Main line smoothing", Constants.En)]
    [HelperName("Сглаживание основной линии", Constants.Ru)]
    [BlockDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowK))]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowK), Constants.Ru)]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowK), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "SlowK")]
    public int SlowK { get; set; } = 3;

    [HelperName("Signal line smoothing", Constants.En)]
    [HelperName("Сглаживание сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowD))]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowD), Constants.Ru)]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SlowD), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "SlowD")]
    public int SlowD { get; set; } = 3;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(DiNapoliStochastic) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(DiNapoliStochastic) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "SignalLine")]
    public bool SignalLine { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.HighPrices, source.LowPrices, source.ClosePrices,
            FastK, SlowK, SlowD, SignalLine);
    }

    internal static double[] Calculate(IList<double> highs, IList<double> lows, IList<double> closes,
        int fastK, int slowK, int slowD, bool signalLine)
    {
        if (fastK is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(FastK));
        if (slowK is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(SlowK));
        if (slowD is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(SlowD));
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", "source");

        var output = new double[closes.Count];
        Span<double> highWindow = stackalloc double[fastK];
        Span<double> lowWindow = stackalloc double[fastK];
        int slot = 0, count = 0;
        double main = 0, signal = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                output[i] = double.NaN;
                count = slot = 0;
                continue;
            }

            // Only include bars seen since the beginning of the series or the last gap.
            bool first = count == 0;
            highWindow[slot] = high;
            lowWindow[slot] = low;
            if (++slot == fastK) slot = 0;
            if (count < fastK) count++;
            for (int j = 0; j < count; j++)
            {
                high = double.MaxNative(high, highWindow[j]);
                low = double.MinNative(low, lowWindow[j]);
            }

            // A flat range has no direction. Scale extreme prices before subtracting.
            double width = high - low;
            double raw = width == 0 ? 50 : double.IsInfinity(width)
                ? 100 * ((close * 0.5 - low * 0.5) / (high * 0.5 - low * 0.5))
                : 100 * ((close - low) / width);

            // Seed both averages from the first observation, even when FastK is one.
            if (first)
            {
                main = signal = raw;
            }
            else
            {
                // Both stages use weight 1/N. The second stage needs today's main line.
                main = slowK == 1 ? raw : main + (raw - main) / slowK;
                if (signalLine)
                    signal = slowD == 1 ? main : signal + (main - signal) / slowD;
            }
            output[i] = signalLine ? signal : main;
        }
        return output;
    }
}
