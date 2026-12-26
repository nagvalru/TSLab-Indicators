using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period Upper Bollinger Band", "Верхняя полоса Боллинджера с переменным периодом")]
[HelperName("Variable-Period Upper Bollinger Band", Language = Constants.En)]
[HelperName("Верхняя полоса Боллинджера с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariableBollingerUpper))]
[BlockHelperDescription(nameof(VariableBollingerUpper), Constants.Ru)]
[BlockHelperDescription(nameof(VariableBollingerUpper), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariableBollingerUpper : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    [HelperName("Width", Constants.En)]
    [HelperName("Ширина", Constants.Ru)]
    [BlockDescription(nameof(VariableBollingerUpper) + "." + nameof(Width))]
    [BlockHelperDescription(nameof(VariableBollingerUpper) + "." + nameof(Width), Constants.Ru)]
    [BlockHelperDescription(nameof(VariableBollingerUpper) + "." + nameof(Width), Constants.En)]
    [HandlerParameter(true, "2", Min = "0.5", Max = "5", Step = "0.5")]
    public double Width { get; set; } = 2;

    private readonly VariableBollingerCalculation _band = new(upper: true);

    public IList<double> Execute(IList<double> source, IList<double> period)
        => _band.Execute(source, period, Width);

    public double Execute(double source, double period, int barNum)
        => _band.Execute(source, period, barNum, Width);
}
