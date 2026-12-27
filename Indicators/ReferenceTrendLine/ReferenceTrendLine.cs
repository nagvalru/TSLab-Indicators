using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RFTL or RSTL Reference Trend Line", "Опорная линия тренда RFTL или RSTL")]
[HelperName("RFTL or RSTL Reference Trend Line", Language = Constants.En)]
[HelperName("Опорная линия тренда RFTL или RSTL", Language = Constants.Ru)]
[BlockDescription(nameof(ReferenceTrendLine))]
[BlockHelperDescription(nameof(ReferenceTrendLine), Constants.Ru)]
[BlockHelperDescription(nameof(ReferenceTrendLine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ReferenceTrendLine : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Slow line (RSTL)", Constants.En)]
    [HelperName("Медленная линия RSTL", Constants.Ru)]
    [BlockDescription(nameof(ReferenceTrendLine) + "." + nameof(DrawRSTL))]
    [BlockHelperDescription(nameof(ReferenceTrendLine) + "." + nameof(DrawRSTL), Constants.Ru)]
    [BlockHelperDescription(nameof(ReferenceTrendLine) + "." + nameof(DrawRSTL), Constants.En)]
    [HandlerParameter(true, "false", Name = "DrawRSTL", NotOptimized = true)]
    public bool DrawRSTL { get; set; }

    // Fixed coefficients, current sample first. These are distinct from
    // the reference filters used by FTLM and STLM.
    private static ReadOnlySpan<double> FastWeights =>
    [
        -0.02232324, 0.02268676, 0.08389067, 0.1463038, 0.19282649,
        0.21002638, 0.19282649, 0.1463038, 0.08389067, 0.02268676,
        -0.02232324, -0.04296564, -0.03980614, -0.02082171, 0.00243636,
        0.0195058, 0.02460929, 0.01799295, 0.0047054, -0.00831985,
        -0.01544722, -0.01456262, -0.0073398, 0.00201852, 0.00902504,
        0.01093067, 0.00766099, 0.00145478, -0.00447175, -0.00750446,
        -0.00671646, -0.00304016, 0.00143433, 0.00457475, 0.00517589,
        0.00336708, 0.00034406, -0.00233637, -0.0035228, -0.00293522,
        -0.00114249, 0.00083536, 0.00215524, 0.00604133, -0.00013046,
    ];

    private static ReadOnlySpan<double> SlowWeights =>
    [
        -0.00514293, -0.00398417, -0.00262594, -0.00107121, 0.00066887,
        0.00258172, 0.00465269, 0.00686394, 0.00919334, 0.0116172,
        0.01411056, 0.01664635, 0.01919533, 0.02172747, 0.0242132,
        0.02662203, 0.02892446, 0.03109071, 0.03309496, 0.03490921,
        0.03651145, 0.03788045, 0.03899804, 0.03984915, 0.04042329,
        0.04071263, 0.04071263, 0.04042329, 0.03984915, 0.03899804,
        0.03788045, 0.03651145, 0.03490921, 0.03309496, 0.03109071,
        0.02892446, 0.02662203, 0.0242132, 0.02172747, 0.01919533,
        0.01664635, 0.01411056, 0.0116172, 0.00919334, 0.00686394,
        0.00465269, 0.00258172, 0.00066887, -0.00107121, -0.00262594,
        -0.00398417, -0.00514293, -0.00609634, -0.00684602, -0.00739452,
        -0.00774847, -0.0079163, -0.0079094, -0.00774085, -0.00742482,
        -0.00697718, -0.00641613, -0.00576108, -0.00502957, -0.00423873,
        -0.00340812, -0.00255923, -0.00170217, -0.00085902, -0.00004113,
        0.000737, 0.00146422, 0.00213007, 0.00272649, 0.00324752,
        0.00368922, 0.00405, 0.00433024, 0.00453068, 0.00465046,
        0.00469058, 0.00466041, 0.00457855, 0.00442491, 0.00423019,
        0.00399201, 0.00372169, 0.00342736, 0.00311822, 0.00280309,
        0.00249088, 0.00219089, 0.00191283, 0.00166683, 0.00146419,
        0.00131867, 0.00124645, 0.00126836, -0.00401854,
    ];

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();

        ReadOnlySpan<double> weights = DrawRSTL ? SlowWeights : FastWeights;
        // Exact sums of the decimal coefficients below. Without normalization
        // a flat input would place RFTL above RSTL at every positive price.
        double total = DrawRSTL ? 0.99999999 : 1.00000003;
        var result = new double[source.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = double.IsFinite(source[i]) ? source[i] : double.NaN;

        // Walk backwards so earlier samples are still the unfiltered input.
        // Leave the incomplete windows unchanged, including on short series.
        for (int i = result.Length - 1; i >= weights.Length - 1; i--)
        {
            double current = result[i];
            double change = 0;
            for (int lag = 1; lag < weights.Length; lag++)
                change += weights[lag] * (result[i - lag] - current);

            double value = current + change / total;
            if (!double.IsFinite(value))
            {
                // Opposite signs can overflow the subtraction above. Scale
                // before subtracting. A genuine gap still propagates as NaN.
                double anchor = current * 0.125;
                change = 0;
                for (int lag = 1; lag < weights.Length; lag++)
                    change += weights[lag] * (result[i - lag] * 0.125 - anchor);
                value = (anchor + change / total) * 8;
            }
            result[i] = value;
        }
        return result;
    }
}
