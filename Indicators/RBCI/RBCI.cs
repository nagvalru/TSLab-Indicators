using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Range Bound Channel Index (RBCI)", "Индекс канала RBCI")]
[HelperName("Range Bound Channel Index (RBCI)", Language = Constants.En)]
[HelperName("Индекс канала RBCI", Language = Constants.Ru)]
[BlockDescription(nameof(RBCI))]
[BlockHelperDescription(nameof(RBCI), Constants.Ru)]
[BlockHelperDescription(nameof(RBCI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RBCI : IBar2DoubleHandler, IStreamHandler
{
    // The coefficients are exact integers in units of 1e-10, newest first.
    // They include the output sign. Their sum is -0.9999999943, not zero.
    private const double Scale = 10_000_000_000;
    private static ReadOnlySpan<double> Weights =>
    [
        355241819400, 293339896500, 184277449600, 53418475670,
        -70231636950, -161762815600, -206566210400, -203266115800,
        -162702390600, -103524012700, -45964239920, -5817527531,
        9559211961, 2191111431, -18617342810, -40433304300,
        -52342243280, -48510862920, -29604408870, -1815496232,
        25919387010, 45358834460, 51808556950, 45422535300,
        30671459820, 14310126580, 2740437883, -260722294,
        5359717954, 16274916400, 27322958560, 33589596820,
        32216514550, 23326257940, 9760510577, -4132650195,
        -14202166770, -17969987350, -15412722800, -8771442423,
        -1561848839, 2797065802, 2245901578, -3278853523,
        -11887841480, -20577410750, -26270409820, -26973742340,
        -22289941280, -13536792430, -3089253193, 6386689841,
        12766707670, 15136918450, 13775160780, 16156173970
    ];

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        int n = Weights.Length;
        var output = new double[closes.Count];
        // Mirror the small ring so each window is contiguous and prices from
        // the security are read once. No state survives between invocations.
        Span<double> window = stackalloc double[2 * n];
        int cursor = 0, filled = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double price = closes[i];
            if (!double.IsFinite(price))
            {
                filled = 0;
                output[i] = double.NaN;
                continue;
            }

            if (--cursor < 0) cursor = n - 1;
            window[cursor] = window[cursor + n] = price;
            if (filled < n && ++filled < n)
            {
                output[i] = double.NaN;
                continue;
            }

            var prices = window.Slice(cursor, n);
            double result = Filter(prices, 1);
            // Extreme prices can overflow an intermediate product even if
            // the final result fits. Rescale by an exact power of two.
            if (!double.IsFinite(result))
                result = Filter(prices, 1.0 / (1L << 48)) * (1L << 48);
            output[i] = double.IsFinite(result) ? result : double.NaN;
        }
        return output;
    }

    private static double Filter(ReadOnlySpan<double> prices, double factor)
    {
        var weights = Weights;
        double sum = 0, residual = 0;
        for (int lag = 0; lag < weights.Length; lag++)
        {
            double price = prices[lag] * factor;
            double term = weights[lag] * price;
            double next = sum + term;
            // Keep the low bits lost in products and in cancellation between
            // large terms of opposite signs.
            double carry = next - sum;
            residual += ((sum - (next - carry)) + (term - carry))
                + Math.FusedMultiplyAdd(weights[lag], price, -term);
            sum = next;
        }
        return (sum + residual) / Scale;
    }
}
