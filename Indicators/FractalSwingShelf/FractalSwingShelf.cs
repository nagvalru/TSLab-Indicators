using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName(nameof(FractalSwingShelf), "Фрактал с подтверждением")]
[HelperName("FractalSwingShelf. Confirmed level", Language = Constants.En)]
[HelperName("Фрактал с подтверждением", Language = Constants.Ru)]
[HelperDescription("Holds the last swing value from the confirmation bar until the next confirmation.", Language = Constants.En)]
[HelperDescription("Показывает уровень вершины или впадины с бара подтверждения и сохраняет его до следующего подтверждённого фрактала.", Language = Constants.Ru)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FractalSwingShelf : IStreamHandler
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
        SwingWindow.Calculate(source, LeftBars, RightBars, SwingMode, hold: true);
}
