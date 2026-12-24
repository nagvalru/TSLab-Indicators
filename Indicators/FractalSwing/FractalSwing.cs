using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName(nameof(FractalSwing), "Фрактал")]
[HelperName("FractalSwing. Swing points", Language = Constants.En)]
[HelperName("Фрактал", Language = Constants.Ru)]
[HelperDescription("Marks a swing on its original bar once the bars to its right are available.", Language = Constants.En)]
[HelperDescription("Отмечает вершину или впадину на баре, где она возникла, после проверки заданного числа баров справа.", Language = Constants.Ru)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FractalSwing : IStreamHandler
{
    [HelperName("Left bars", Constants.En)]
    [HelperName("Баров слева", Constants.Ru)]
    [HandlerParameter(true, "2", Min = "1", Max = "50", EditorMin = "1", EditorMax = "50", Step = "1", Name = "LeftBars")]
    public int LeftBars { get; set; } = 2;

    [HelperName("Right bars", Constants.En)]
    [HelperName("Баров справа", Constants.Ru)]
    [HandlerParameter(true, "2", Min = "1", Max = "50", EditorMin = "1", EditorMax = "50", Step = "1", Name = "RightBars")]
    public int RightBars { get; set; } = 2;

    [HelperName("Mode", Constants.En)]
    [HelperName("Режим", Constants.Ru)]
    [HandlerParameter(true, "Auto", Name = "SwingMode", NotOptimized = true)]
    public string SwingMode { get; set; } = "Auto";

    public IList<double> Execute(IList<double> source) =>
        SwingWindow.Calculate(source, LeftBars, RightBars, SwingMode, hold: false);
}
