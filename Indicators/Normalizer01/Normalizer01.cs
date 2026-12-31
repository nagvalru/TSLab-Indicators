using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Normalizer (0 to 1)", "Нормализатор от 0 до 1")]
[HelperName("Normalizer (0 to 1)", Language = Constants.En)]
[HelperName("Нормализатор от 0 до 1", Language = Constants.Ru)]
[BlockDescription(nameof(Normalizer01))]
[BlockHelperDescription(nameof(Normalizer01), Constants.Ru)]
[BlockHelperDescription(nameof(Normalizer01), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Normalizer01 : IStreamHandler, IOneSourceHandler, IDoubleInputs, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(Normalizer01) + "." + nameof(NormalizationPeriod))]
    [BlockHelperDescription(nameof(Normalizer01) + "." + nameof(NormalizationPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(Normalizer01) + "." + nameof(NormalizationPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30")]
    public int NormalizationPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source) =>
        Normalizer.Calculate(source, NormalizationPeriod, 1);
}
