using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fast or Slow Trend Line Momentum (FTLM or STLM)", "Импульс линии тренда FTLM или STLM")]
[HelperName("Fast or Slow Trend Line Momentum (FTLM or STLM)", Language = Constants.En)]
[HelperName("Импульс линии тренда FTLM или STLM", Language = Constants.Ru)]
[BlockDescription(nameof(TrendLineMomentum))]
[BlockHelperDescription(nameof(TrendLineMomentum), Constants.Ru)]
[BlockHelperDescription(nameof(TrendLineMomentum), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrendLineMomentum : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Slow momentum (STLM)", Constants.En)]
    [HelperName("Медленный импульс STLM", Constants.Ru)]
    [BlockDescription(nameof(TrendLineMomentum) + "." + nameof(DrawSTLM))]
    [BlockHelperDescription(nameof(TrendLineMomentum) + "." + nameof(DrawSTLM), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendLineMomentum) + "." + nameof(DrawSTLM), Constants.En)]
    [HandlerParameter(true, "false", Name = "DrawSTLM", NotOptimized = true)]
    public bool DrawSTLM { get; set; }

    // The pair starts both differences at lag 90. Its slow reference
    // uses 91 weights, distinct from the separate RSTL indicator.
    private static ReadOnlySpan<double> SlowReference =>
    [
        -0.0074151919, -0.0060698985, -0.0044979052, -0.0027054278,
        -0.0007031702, 0.0014951741, 0.0038713513, 0.0064043271,
        0.0090702334, 0.0118431116, 0.0146922652, 0.0175884606,
        0.0204976517, 0.0233865835, 0.0262218588, 0.0289681736,
        0.0315922931, 0.0340614696, 0.0363444061, 0.0384120882,
        0.0402373884, 0.0417969735, 0.0430701377, 0.0440399188,
        0.0446941124, 0.0450230100, 0.0450230100, 0.0446941124,
        0.0440399188, 0.0430701377, 0.0417969735, 0.0402373884,
        0.0384120882, 0.0363444061, 0.0340614696, 0.0315922931,
        0.0289681736, 0.0262218588, 0.0233865835, 0.0204976517,
        0.0175884606, 0.0146922652, 0.0118431116, 0.0090702334,
        0.0064043271, 0.0038713513, 0.0014951741, -0.0007031702,
        -0.0027054278, -0.0044979052, -0.0060698985, -0.0074151919,
        -0.0085278517, -0.0094111161, -0.0100658241, -0.0104994302,
        -0.0107227904, -0.0107450280, -0.0105824763, -0.0102517019,
        -0.0097708805, -0.0091581551, -0.0084345004, -0.0076214397,
        -0.0067401718, -0.0058083144, -0.0048528295, -0.0038816271,
        -0.0029244713, -0.0019911267, -0.0010974211, -0.0002535559,
        0.0005231953, 0.0012297491, 0.0018539149, 0.0023994354,
        0.0028490136, 0.0032221429, 0.0034936183, 0.0036818974,
        0.0038037944, 0.0038338964, 0.0037975350, 0.0036986051,
        0.0035521320, 0.0033559226, 0.0031224409, 0.0028550092,
        0.0025688349, 0.0022682355, 0.0073925495,
    ];

    public IList<double> Execute(IList<double> source) => DrawSTLM
        ? FastTrendMomentum.Difference(source, AdaptiveTrendLine.SlowWeights, SlowReference, 90, true)
        : FastTrendMomentum.Difference(source, FastAdaptiveTrendLine.Weights, FastTrendMomentum.ReferenceWeights, 90, true);
}
