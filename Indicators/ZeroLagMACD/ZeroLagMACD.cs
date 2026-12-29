using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("DEMA MACD", "MACD на DEMA")]
[HelperName("DEMA MACD", Language = Constants.En)]
[HelperName("MACD на DEMA", Language = Constants.Ru)]
[BlockDescription(nameof(ZeroLagMACD))]
[BlockHelperDescription(nameof(ZeroLagMACD), Constants.Ru)]
[BlockHelperDescription(nameof(ZeroLagMACD), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ZeroLagMACD : IStreamHandler
{
    [HelperName("Fast DEMA period", Constants.En)]
    [HelperName("Период быстрой DEMA", Constants.Ru)]
    [BlockDescription(nameof(ZeroLagMACD) + "." + nameof(FP))]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(FP), Constants.Ru)]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(FP), Constants.En)]
    [HandlerParameter(true, "12", Min = "5", Max = "100", Step = "5", EditorMin = "1", Name = "FP")]
    public int FP { get; set; } = 12;

    [HelperName("Slow DEMA period", Constants.En)]
    [HelperName("Период медленной DEMA", Constants.Ru)]
    [BlockDescription(nameof(ZeroLagMACD) + "." + nameof(SP))]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SP), Constants.Ru)]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SP), Constants.En)]
    [HandlerParameter(true, "26", Min = "5", Max = "100", Step = "5", EditorMin = "1", Name = "SP")]
    public int SP { get; set; } = 26;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(ZeroLagMACD) + "." + nameof(SignalP))]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SignalP), Constants.Ru)]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SignalP), Constants.En)]
    [HandlerParameter(true, "9", Min = "5", Max = "50", Step = "1", EditorMin = "1", Name = "SignalP")]
    public int SignalP { get; set; } = 9;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(ZeroLagMACD) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(ZeroLagMACD) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "SignalLine")]
    public bool SignalLine { get; set; }

    // For an EMA with decay d = 1 - alpha, the residual (I - EMA)x
    // satisfies r[i] = d * (r[i-1] + x[i] - x[i-1]). The residual of
    // DEMA = 2 EMA - EMA² is (I - EMA)² x. Apply the two differences
    // first so that a linear ramp leaves only a decaying transient.
    private struct Lag(int period)
    {
        private readonly double decay = (period - 1.0) / (period + 1.0);
        private double first;
        private double second;

        public double Next(double changeOfSlope)
        {
            first = decay * (first + changeOfSlope);
            second = decay * (second + first);
            return second;
        }
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int fast = FP, slow = SP, period = SignalP;
        bool signal = SignalLine;
        if (fast < 1) throw new ArgumentOutOfRangeException(nameof(FP));
        if (slow < 1) throw new ArgumentOutOfRangeException(nameof(SP));
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(SignalP));

        var result = new double[source.Count];
        double alpha = 2.0 / (period + 1.0);
        double decay = (period - 1.0) / (period + 1.0);
        var fastLag = new Lag(fast);
        var slowLag = new Lag(slow);
        double previous = double.NaN, slope = 0, mean = 0, twice = 0;
        for (int i = 0; i < result.Length; i++)
        {
            // Reserve headroom for finite differences and DEMA overshoot.
            double price = source[i] * 0.03125;
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }

            if (double.IsNaN(previous))
            {
                // Both price DEMAs start at the first valid price after a gap.
                // MACD and its two signal EMAs therefore start at zero.
                previous = price;
                slope = mean = twice = 0;
                fastLag = new Lag(fast);
                slowLag = new Lag(slow);
                continue;
            }

            double delta = price - previous;
            double change = delta - slope;
            previous = price;
            slope = delta;
            // Subtract the small residuals instead of nearly equal prices.
            double line = slowLag.Next(change) - fastLag.Next(change);
            if (signal)
            {
                mean = alpha * line + decay * mean;
                twice = alpha * mean + decay * twice;
                line = 2 * mean - twice;
            }
            result[i] = 32 * line;
        }
        return result;
    }
}
