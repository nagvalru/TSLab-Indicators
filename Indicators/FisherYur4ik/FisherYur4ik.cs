using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fisher Transform Yur4ik", "Преобразование Фишера Yur4ik")]
[HelperName("Fisher Transform Yur4ik", Language = Constants.En)]
[HelperName("Преобразование Фишера Yur4ik", Language = Constants.Ru)]
[BlockDescription(nameof(FisherYur4ik))]
[BlockHelperDescription(nameof(FisherYur4ik), Constants.Ru)]
[BlockHelperDescription(nameof(FisherYur4ik), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FisherYur4ik : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FisherYur4ik) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FisherYur4ik) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherYur4ik) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", EditorMin = "1")]
    public int Period { get; set; } = 20;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(Period));
        // Yur4ik feeds the clipped position back into the next smoothing step.
        return FisherCalculation.Calculate(source, n, 0.67, 0.5, clipFeedback: true);
    }
}
