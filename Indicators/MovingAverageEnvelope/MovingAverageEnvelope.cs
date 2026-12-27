using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Moving Average Envelope", "Конверт скользящей средней")]
[HelperName("Moving Average Envelope", Language = Constants.En)]
[HelperName("Конверт скользящей средней", Language = Constants.Ru)]
[BlockDescription(nameof(MovingAverageEnvelope))]
[BlockHelperDescription(nameof(MovingAverageEnvelope), Constants.Ru)]
[BlockHelperDescription(nameof(MovingAverageEnvelope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MovingAverageEnvelope : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(MovingAverageEnvelope) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "20", Step = "2")]
    public int Period { get; set; } = 14;

    [HelperName("Offset (0.1% units)", Constants.En)]
    [HelperName("Отступ (в десятых долях процента)", Constants.Ru)]
    [BlockDescription(nameof(MovingAverageEnvelope) + "." + nameof(K))]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(K), Constants.Ru)]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(K), Constants.En)]
    [HandlerParameter(true, "10", Min = "0", Max = "1000", Step = "10")]
    public int K { get; set; } = 10;

    [HelperName("Lower band", Constants.En)]
    [HelperName("Нижняя граница", Constants.Ru)]
    [BlockDescription(nameof(MovingAverageEnvelope) + "." + nameof(ShowLowBand))]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(ShowLowBand), Constants.Ru)]
    [BlockHelperDescription(nameof(MovingAverageEnvelope) + "." + nameof(ShowLowBand), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool ShowLowBand { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(Period, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(K);
        var prices = source.ClosePrices;
        var result = new double[prices.Count];
        double factor = 1 + (ShowLowBand ? -K : K) / 1000.0;

        // A missing or extreme price must have no influence once it leaves the window.
        for (int i = 0; i < result.Length; ++i)
        {
            int count = Math.Min(Period, i + 1);
            double sum = 0, correction = 0;
            for (int j = i + 1 - count; j <= i; ++j)
            {
                double price = prices[j];
                if (!double.IsFinite(price))
                {
                    sum = double.NaN;
                    break;
                }
                double next = sum + price;
                correction += Math.Abs(sum) >= Math.Abs(price)
                    ? (sum - next) + price
                    : (price - next) + sum;
                sum = next;
            }
            result[i] = (sum + correction) / count * factor;
        }
        return result;
    }
}
