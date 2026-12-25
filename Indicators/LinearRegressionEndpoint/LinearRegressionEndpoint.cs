using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators.LinearRegressionEndpoint;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Linear Regression Endpoint", "Конечная точка линейной регрессии")]
[HelperName("Linear Regression Endpoint", Language = Constants.En)]
[HelperName("Конечная точка линейной регрессии", Language = Constants.Ru)]
[BlockDescription(nameof(LinearRegressionEndpoint))]
[BlockHelperDescription(nameof(LinearRegressionEndpoint), Constants.Ru)]
[BlockHelperDescription(nameof(LinearRegressionEndpoint), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LinearRegressionEndpoint : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(LinearRegressionEndpoint) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(LinearRegressionEndpoint) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(LinearRegressionEndpoint) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "500", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 14;

    // Evaluate the fitted line at the last bar of each window (x = Period - 1).
    public IList<double> Execute(IList<double> source) =>
        RollingLinearRegression.Fit(source, Period, offset: 0);
}
