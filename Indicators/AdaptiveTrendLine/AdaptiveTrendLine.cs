using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("FATL or SATL Trend Line", "Линия тренда FATL или SATL")]
[HelperName("FATL or SATL Trend Line", Language = Constants.En)]
[HelperName("Линия тренда FATL или SATL", Language = Constants.Ru)]
[BlockDescription(nameof(AdaptiveTrendLine))]
[BlockHelperDescription(nameof(AdaptiveTrendLine), Constants.Ru)]
[BlockHelperDescription(nameof(AdaptiveTrendLine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdaptiveTrendLine : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Slow line (SATL)", Constants.En)]
    [HelperName("Медленная линия SATL", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveTrendLine) + "." + nameof(DrawSATL))]
    [BlockHelperDescription(nameof(AdaptiveTrendLine) + "." + nameof(DrawSATL), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveTrendLine) + "." + nameof(DrawSATL), Constants.En)]
    [HandlerParameter(true, "false", Name = "DrawSATL", NotOptimized = true)]
    public bool DrawSATL { get; set; }

    // SATL coefficients in descending time order, starting at the current bar.
    // The negative middle section can carry the line past a new price level.
    internal static ReadOnlySpan<double> SlowWeights =>
    [
        0.0982862174, 0.0975682269, 0.0961401078, 0.0940230544,
        0.0912437090, 0.0878391006, 0.0838544303, 0.0793406350,
        0.0743569346, 0.0689666682, 0.0632381578, 0.0572428925,
        0.0510534242, 0.0447468229, 0.0383959950, 0.0320735368,
        0.0258537721, 0.0198005183, 0.0139807863, 0.0084512448,
        0.0032639979, -0.0015350359, -0.0059060082, -0.0098190256,
        -0.0132507215, -0.0161875265, -0.0186164872, -0.0205446727,
        -0.0219739146, -0.0229204861, -0.0234080863, -0.0234566315,
        -0.0231017777, -0.0223796900, -0.0213300463, -0.0199924534,
        -0.0184126992, -0.0166377699, -0.0147139428, -0.0126796776,
        -0.0105938331, -0.0084736770, -0.0063841850, -0.0043466731,
        -0.0023956944, -0.0005535180, 0.0011421469, 0.0026845693,
        0.0040471369, 0.0052380201, 0.0062194591, 0.0070340085,
        0.0076266453, 0.0080376628, 0.0083037666, 0.0083694798,
        0.0082901022, 0.0080741359, 0.0077543820, 0.0073260526,
        0.0068163569, 0.0062325477, 0.0056078229, 0.0049516078,
        0.0161380976,
    ];

    // Choose the weights before processing the series. In particular, the fast
    // sum must start from zero, not from a copy of the input on bars 40–65.
    public IList<double> Execute(IList<double> source) => DrawSATL
        ? FastAdaptiveTrendLine.Apply(source, SlowWeights)
        : FastAdaptiveTrendLine.Calculate(source);
}
