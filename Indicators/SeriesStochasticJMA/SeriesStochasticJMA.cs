using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Stochastic of a Series with JMA Smoothing", "Стохастик ряда со сглаживанием JMA")]
[HelperName("Stochastic of a Series with JMA Smoothing", Language = Constants.En)]
[HelperName("Стохастик ряда со сглаживанием JMA", Language = Constants.Ru)]
[BlockDescription(nameof(SeriesStochasticJMA))]
[BlockHelperDescription(nameof(SeriesStochasticJMA), Constants.Ru)]
[BlockHelperDescription(nameof(SeriesStochasticJMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SeriesStochasticJMA : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(SeriesStochasticJMA) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Kperiod")]
    public int Kperiod { get; set; } = 14;

    [HelperName("%D line", Constants.En)]
    [HelperName("Линия %D", Constants.Ru)]
    [BlockDescription(nameof(SeriesStochasticJMA) + "." + nameof(D))]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(D), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(D), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "D")]
    public bool D { get; set; } = false;

    [HelperName("JMA period", Constants.En)]
    [HelperName("Период JMA", Constants.Ru)]
    [BlockDescription(nameof(SeriesStochasticJMA) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(SeriesStochasticJMA) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "postSmooth")]
    public int postSmooth { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // All three prices come from one series. Intrabar highs and lows do not
        // enter a calculation on closes. The original filter uses zero phase.
        return StochasticJMA.Calculate(source, source, source, Kperiod, D, postSmooth, 0);
    }
}
