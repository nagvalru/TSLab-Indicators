using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period EMA", "EMA с переменным периодом")]
[HelperName("Variable-Period EMA", Language = Constants.En)]
[HelperName("EMA с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodEMA))]
[BlockHelperDescription(nameof(VariablePeriodEMA), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodEMA : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    private readonly VariableEmaSeries _series = new();

    public IList<double> Execute(IList<double> source, IList<double> period)
        => VariableEmaSeries.Compute(source, period);

    public double Execute(double source, double period, int barNum)
        => _series.Update(source, period, barNum);
}
