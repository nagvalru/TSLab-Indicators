using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fisher Transform m11", "Преобразование Фишера m11")]
[HelperName("Fisher Transform m11", Language = Constants.En)]
[HelperName("Преобразование Фишера m11", Language = Constants.Ru)]
[BlockDescription(nameof(FisherM11))]
[BlockHelperDescription(nameof(FisherM11), Constants.Ru)]
[BlockHelperDescription(nameof(FisherM11), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FisherM11 : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100")]
    public int Period { get; set; } = 10;

    [HelperName("Price smoothing", Constants.En)]
    [HelperName("Сглаживание цены", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(PriceSmoothing), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0", Max = "0.9999", Step = "0.1", EditorMin = "0", EditorMax = "0.9999")]
    public double PriceSmoothing { get; set; } = 0.3;

    [HelperName("Index smoothing", Constants.En)]
    [HelperName("Сглаживание индекса", Constants.Ru)]
    [BlockDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing))]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherM11) + "." + nameof(IndexSmoothing), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0", Max = "0.9999", Step = "0.1", EditorMin = "0", EditorMax = "0.9999")]
    public double IndexSmoothing { get; set; } = 0.3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        double a = PriceSmoothing, b = IndexSmoothing;
        if (n is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(Period));
        if (!(a >= 0 && a <= 0.9999)) throw new ArgumentOutOfRangeException(nameof(PriceSmoothing));
        if (!(b >= 0 && b <= 0.9999)) throw new ArgumentOutOfRangeException(nameof(IndexSmoothing));

        return FisherCalculation.Calculate(source, n, a, b, clipFeedback: false);
    }
}
