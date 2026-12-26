using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period Lower Bollinger Band", "Нижняя полоса Боллинджера с переменным периодом")]
[HelperName("Variable-Period Lower Bollinger Band", Language = Constants.En)]
[HelperName("Нижняя полоса Боллинджера с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariableBollingerLower))]
[BlockHelperDescription(nameof(VariableBollingerLower), Constants.Ru)]
[BlockHelperDescription(nameof(VariableBollingerLower), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariableBollingerLower : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    [HelperName("Width", Constants.En)]
    [HelperName("Ширина", Constants.Ru)]
    [BlockDescription(nameof(VariableBollingerLower) + "." + nameof(Width))]
    [BlockHelperDescription(nameof(VariableBollingerLower) + "." + nameof(Width), Constants.Ru)]
    [BlockHelperDescription(nameof(VariableBollingerLower) + "." + nameof(Width), Constants.En)]
    [HandlerParameter(true, "2", Min = "0.5", Max = "5", Step = "0.5")]
    public double Width { get; set; } = 2;

    private readonly VariableBollingerCalculation _band = new(upper: false);

    public IList<double> Execute(IList<double> source, IList<double> period)
        => _band.Execute(source, period, Width);

    public double Execute(double source, double period, int barNum)
        => _band.Execute(source, period, barNum, Width);
}
