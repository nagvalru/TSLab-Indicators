using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Slow Stochastic of a Series", "Медленный стохастик ряда")]
[HelperName("Slow Stochastic of a Series", Language = Constants.En)]
[HelperName("Медленный стохастик ряда", Language = Constants.Ru)]
[BlockDescription(nameof(SeriesSlowStochastic))]
[BlockHelperDescription(nameof(SeriesSlowStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(SeriesSlowStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SeriesSlowStochastic : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(SeriesSlowStochastic) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(SeriesSlowStochastic) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesSlowStochastic) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Kperiod")]
    public int Kperiod { get; set; } = 14;

    [HelperName("%D line", Constants.En)]
    [HelperName("Линия %D", Constants.Ru)]
    [BlockDescription(nameof(SeriesSlowStochastic) + "." + nameof(D))]
    [BlockHelperDescription(nameof(SeriesSlowStochastic) + "." + nameof(D), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesSlowStochastic) + "." + nameof(D), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "D")]
    public bool D { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Measure the current value against the extremes of this same series.
        // On a series of closes, prices traded only inside a candle are excluded.
        return SlowStochastic.Calculate(source, source, source, Kperiod, D);
    }
}
