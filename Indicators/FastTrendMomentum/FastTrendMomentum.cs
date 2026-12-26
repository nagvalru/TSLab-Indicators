using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fast Trend Line Momentum (FTLM)", "Импульс быстрой линии FTLM")]
[HelperName("Fast Trend Line Momentum (FTLM)", Language = Constants.En)]
[HelperName("Импульс быстрой линии FTLM", Language = Constants.Ru)]
[BlockDescription(nameof(FastTrendMomentum))]
[BlockHelperDescription(nameof(FastTrendMomentum), Constants.Ru)]
[BlockHelperDescription(nameof(FastTrendMomentum), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FastTrendMomentum : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    // Reference kernel for FTLM, distinct from the standalone RFTL variant.
    // Lag zero is the current bar. Keep the two sums separate: rounding can
    // change the sign near a zero crossing.
    private static ReadOnlySpan<double> ReferenceWeights =>
    [
        -0.0025097319, 0.0513007762, 0.1142800493, 0.1699342860,
        0.2025269304, 0.2025269304, 0.1699342860, 0.1142800493,
        0.0513007762, -0.0025097319, -0.0353166244, -0.0433375629,
        -0.0311244617, -0.0088618137, 0.0120580088, 0.0233183633,
        0.0221931304, 0.0115769653, -0.0022157966, -0.0126536111,
        -0.0157416029, -0.0113395830, -0.0025905610, 0.0059521459,
        0.0105212252, 0.0096970755, 0.0046585685, -0.0017079230,
        -0.0063513565, -0.0074539350, -0.0050439973, -0.0007459678,
        0.0032271474, 0.0051357867, 0.0044454862, 0.0018784961,
        -0.0011065767, -0.0031162862, -0.0033443253, -0.0022163335,
        0.0002573669, 0.0003650790, 0.0060440751, 0.0018747783,
    ];

    public IList<double> Execute(IList<double> source) => Calculate(source);

    internal static IList<double> Calculate(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0)
            return Array.Empty<double>();

        var values = new double[source.Count];
        for (int i = 0; i < values.Length; i++)
        {
            double sample = source[i];
            values[i] = double.IsFinite(sample) ? sample : double.NaN;
        }

        // All earlier samples remain untouched while iterating backwards.
        // Preserve the original 44 leading input values, even on a short series.
        var fast = FastAdaptiveTrendLine.Weights;
        var reference = ReferenceWeights;
        for (int i = values.Length - 1; i >= reference.Length; i--)
        {
            double a = 0, b = 0;
            int k = 0;
            for (; k < fast.Length; k++)
            {
                double x = values[i - k];
                a += fast[k] * x;
                b += reference[k] * x;
            }
            for (; k < reference.Length; k++)
                b += reference[k] * values[i - k];

            // Either sum can overflow before cancellation. Scale both inputs
            // by the same power of two and restore the difference only.
            if (double.IsInfinity(a) || double.IsInfinity(b))
            {
                a = b = 0;
                for (k = 0; k < fast.Length; k++)
                    a += fast[k] * (values[i - k] * 0.125);
                for (k = 0; k < reference.Length; k++)
                    b += reference[k] * (values[i - k] * 0.125);
                values[i] = (a - b) * 8;
            }
            else
                values[i] = a - b;
        }
        return values;
    }
}
