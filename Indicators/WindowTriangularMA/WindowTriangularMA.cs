using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Triangular Moving Average by Window Length", "Треугольная средняя по длине окна")]
[HelperName("Triangular Moving Average by Window Length", Language = Constants.En)]
[HelperName("Треугольная средняя по длине окна", Language = Constants.Ru)]
[BlockDescription(nameof(WindowTriangularMA))]
[BlockHelperDescription(nameof(WindowTriangularMA), Constants.Ru)]
[BlockHelperDescription(nameof(WindowTriangularMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WindowTriangularMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(WindowTriangularMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(WindowTriangularMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(WindowTriangularMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        // A window of 2k bars needs lengths k and k + 1. For 2k + 1
        // both lengths are k + 1. The first full result is on bar n.
        int n = Math.Clamp(Period, 5, 30);
        return TriangularMA.Smooth(source, (n + 1) / 2, n / 2 + 1);
    }
}
