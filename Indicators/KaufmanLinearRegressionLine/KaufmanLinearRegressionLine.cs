using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators.KaufmanLinearRegressionLine;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Kaufman Linear Regression Line", "Линия линейной регрессии Kaufman")]
[HelperName("Kaufman Linear Regression Line", Language = Constants.En)]
[HelperName("Линия линейной регрессии Kaufman", Language = Constants.Ru)]
[BlockDescription(nameof(KaufmanLinearRegressionLine))]
[BlockHelperDescription(nameof(KaufmanLinearRegressionLine), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanLinearRegressionLine), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanLinearRegressionLine : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_period), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "5000", Step = "1", Name = "_period", NotOptimized = false)]
    public int _period { get; set; } = 14;

    [HelperName("Offset (bars)", Constants.En)]
    [HelperName("Смещение в барах", Constants.Ru)]
    [BlockDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar))]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanLinearRegressionLine) + "." + nameof(_forecastBar), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "_forecastBar", NotOptimized = false)]
    public int _forecastBar { get; set; }

    public IList<double> Execute(IList<double> source) =>
        RollingLinearRegression.Fit(source, _period, _forecastBar);
}
