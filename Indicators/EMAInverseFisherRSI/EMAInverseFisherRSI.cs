using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("EMA Inverse Fisher RSI", "Обратное преобразование Фишера для RSI с EMA")]
[HelperName("EMA Inverse Fisher RSI", Language = Constants.En)]
[HelperName("Обратное преобразование Фишера для RSI с EMA", Language = Constants.Ru)]
[BlockDescription(nameof(EMAInverseFisherRSI))]
[BlockHelperDescription(nameof(EMAInverseFisherRSI), Constants.Ru)]
[BlockHelperDescription(nameof(EMAInverseFisherRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EMAInverseFisherRSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(EMAInverseFisherRSI) + "." + nameof(RSI_Period))]
    [BlockHelperDescription(nameof(EMAInverseFisherRSI) + "." + nameof(RSI_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EMAInverseFisherRSI) + "." + nameof(RSI_Period), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "25", Step = "1", EditorMin = "3", EditorMax = "25", Name = "RSI_Period")]
    public int RSI_Period { get; set; } = 5;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(EMAInverseFisherRSI) + "." + nameof(MA_Period))]
    [BlockHelperDescription(nameof(EMAInverseFisherRSI) + "." + nameof(MA_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EMAInverseFisherRSI) + "." + nameof(MA_Period), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "MA_Period")]
    public int MA_Period { get; set; } = 9;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (RSI_Period is < 3 or > 25) throw new ArgumentOutOfRangeException(nameof(RSI_Period));
        if (MA_Period is < 3 or > 50) throw new ArgumentOutOfRangeException(nameof(MA_Period));
        if (source.Count == 0) return Array.Empty<double>();

        // Use the ordinary TSLab RSI (gain and loss weights 2/(period+1)).
        // It starts at 50 and restarts at 50 on the first price after a gap.
        var result = new double[source.Count];
        DynamicZoneRSI.CalculateRsi(source, result, RSI_Period);

        double alpha = 2.0 / (MA_Period + 1);
        double sum = 0, average = 0;
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double rsi = result[i];
            if (!double.IsFinite(rsi))
            {
                sum = average = 0;
                count = 0;
                continue;
            }

            // Seed EMA with the expanding mean through MA_Period samples.
            // Keep the original two leading zeros, but include both RSI
            // observations in the average used by the third and later bars.
            double value = (rsi - 50) / 10;
            if (count < MA_Period)
            {
                sum += value;
                average = sum / ++count;
            }
            else
                average += alpha * (value - average);

            // tanh(x) = (exp(2x)-1)/(exp(2x)+1), accurate near zero.
            result[i] = count < 3 ? 0 : Math.Tanh(average);
        }
        return result;
    }
}
