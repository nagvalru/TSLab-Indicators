using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period MACD", "MACD с переменными периодами")]
[HelperName("Variable-Period MACD", Language = Constants.En)]
[HelperName("MACD с переменными периодами", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodMACD))]
[BlockHelperDescription(nameof(VariablePeriodMACD), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodMACD), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "FastPeriod")]
[Input(2, TemplateTypes.DOUBLE, false, "SlowPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodMACD : IStreamHandler, IThreeSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    private readonly VariableEmaSeries _series = new();

    public IList<double> Execute(IList<double> source, IList<double> fastPeriod, IList<double> slowPeriod)
    {
        ArgumentNullException.ThrowIfNull(slowPeriod);
        return VariableEmaSeries.Compute(source, fastPeriod, slowPeriod);
    }

    public double Execute(double source, double fastPeriod, double slowPeriod, int barNum)
        => _series.Update(source, fastPeriod, barNum, slowPeriod);
}
