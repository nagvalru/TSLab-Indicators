using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Bar Midpoint PCCI", "PCCI по середине свечи")]
[HelperName("Bar Midpoint PCCI", Language = Constants.En)]
[HelperName("PCCI по середине свечи", Language = Constants.Ru)]
[BlockDescription(nameof(PCCI))]
[BlockHelperDescription(nameof(PCCI), Constants.Ru)]
[BlockHelperDescription(nameof(PCCI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PCCI : IBar2DoubleHandler, IStreamHandler
{
    // This variant compares the bar midpoint with a filter of closes.
    // The 40 coefficients are in units of 1e-8, newest first. Their rounded
    // sum differs from 1. Normalize by the actual sum to preserve a flat price.
    private const int WeightSum = 100_000_004;
    private static ReadOnlySpan<int> Weights =>
    [
        36423990, 33441085, 25372851, 14548806, 3934469,
        -3871426, -7451349, -6903411, -3611022, 422528,
        3382809, 4267885, 3120441, 816037, -1442877,
        -2678947, -2525534, -1272910, 350063, 1565175,
        1895659, 1328613, 252297, -775517, -1301467,
        -1164808, -527241, 248750, 793380, 897632,
        583939, 59669, -405186, -610944, -509042,
        -198138, 144873, 373774, 1047723, -22625
    ];

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        if (closes.Count == 0) return Array.Empty<double>();
        var output = new double[closes.Count];
        if (output.Length < Weights.Length) return output;
        var highs = source.HighPrices;
        var lows = source.LowPrices;

        // Leave the first 39 bars at zero. A missing close affects only
        // windows containing it. We need the high and low only on this bar.
        for (int i = Weights.Length - 1; i < output.Length; i++)
        {
            double high = highs[i], low = lows[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || high < low)
            {
                output[i] = double.NaN;
                continue;
            }

            double value = Difference(closes, i, high, low, 1);
            // Scale by a power of two if extreme finite prices overflowed
            // an intermediate product. Nonfinite closes still give NaN.
            if (!double.IsFinite(value))
                value = Difference(closes, i, high, low, 1.0 / (1 << 30)) * (1 << 30);
            output[i] = double.IsFinite(value) ? value : double.NaN;
        }
        return output;
    }

    private static double Difference(IList<double> closes, int i, double high, double low, double scale)
    {
        // Center before weighting to retain small movements at large price
        // levels. The lag-zero term vanishes. Compensate for signed weights.
        double current = closes[i] * scale, sum = 0, correction = 0;
        var weights = Weights;
        for (int lag = 1; lag < weights.Length; lag++)
        {
            double term = weights[lag] * (closes[i - lag] * scale - current);
            double next = sum + term;
            correction += Math.Abs(sum) >= Math.Abs(term)
                ? (sum - next) + term : (term - next) + sum;
            sum = next;
        }
        double offset = ((high * scale - current) + (low * scale - current)) * 0.5;
        return offset - (sum + correction) / WeightSum;
    }
}
