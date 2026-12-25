using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName(nameof(FractalSwingShelf), "Фрактал с подтверждением")]
[HelperName("FractalSwingShelf. Confirmed level", Language = Constants.En)]
[HelperName("Фрактал с подтверждением", Language = Constants.Ru)]
[BlockDescription(nameof(FractalSwingShelf))]
[BlockHelperDescription(nameof(FractalSwingShelf), Constants.Ru)]
[BlockHelperDescription(nameof(FractalSwingShelf), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FractalSwingShelf : IStreamHandler
{
    [HelperName("Left bars", Constants.En)]
    [HelperName("Баров слева", Constants.Ru)]
    [BlockDescription(nameof(FractalSwingShelf) + "." + nameof(LeftBars))]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(LeftBars), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(LeftBars), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "50", EditorMin = "1", EditorMax = "50", Step = "1", Name = "LeftBars")]
    public int LeftBars { get; set; } = 2;

    [HelperName("Right bars", Constants.En)]
    [HelperName("Баров справа", Constants.Ru)]
    [BlockDescription(nameof(FractalSwingShelf) + "." + nameof(RightBars))]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(RightBars), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(RightBars), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "50", EditorMin = "1", EditorMax = "50", Step = "1", Name = "RightBars")]
    public int RightBars { get; set; } = 2;

    [HelperName("Mode", Constants.En)]
    [HelperName("Режим", Constants.Ru)]
    [BlockDescription(nameof(FractalSwingShelf) + "." + nameof(SwingMode))]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(SwingMode), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalSwingShelf) + "." + nameof(SwingMode), Constants.En)]
    [HandlerParameter(true, "Auto", Name = "SwingMode", NotOptimized = true)]
    public string SwingMode { get; set; } = "Auto";

    public IList<double> Execute(IList<double> source) =>
        SwingWindow.Calculate(source, LeftBars, RightBars, SwingMode, hold: true);
}
