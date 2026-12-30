using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double Stochastic of a Series", "Двойной стохастик ряда")]
[HelperName("Double Stochastic of a Series", Language = Constants.En)]
[HelperName("Двойной стохастик ряда", Language = Constants.Ru)]
[BlockDescription(nameof(SeriesDoubleStochastic))]
[BlockHelperDescription(nameof(SeriesDoubleStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(SeriesDoubleStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SeriesDoubleStochastic : IStreamHandler
{
    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(SeriesDoubleStochastic) + "." + nameof(StochPeriod))]
    [BlockHelperDescription(nameof(SeriesDoubleStochastic) + "." + nameof(StochPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesDoubleStochastic) + "." + nameof(StochPeriod), Constants.En)]
    [HandlerParameter(true, "55", Min = "1", Max = "80", Step = "1", EditorMin = "1", EditorMax = "80", Name = "StochPeriod")]
    public int StochPeriod { get; set; } = 55;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(SeriesDoubleStochastic) + "." + nameof(EmaSmoothPeriod))]
    [BlockHelperDescription(nameof(SeriesDoubleStochastic) + "." + nameof(EmaSmoothPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesDoubleStochastic) + "." + nameof(EmaSmoothPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "5", Max = "25", Step = "5", EditorMin = "5", EditorMax = "25", Name = "EmaSmoothPeriod")]
    public int EmaSmoothPeriod { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Both extrema and the current value come from the connected series.
        return DoubleStochastic.Calculate(source, source, source, StochPeriod, EmaSmoothPeriod);
    }
}
