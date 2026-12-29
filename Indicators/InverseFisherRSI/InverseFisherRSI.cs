using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Inverse Fisher RSI", "Обратное преобразование Фишера для RSI")]
[HelperName("Inverse Fisher RSI", Language = Constants.En)]
[HelperName("Обратное преобразование Фишера для RSI", Language = Constants.Ru)]
[BlockDescription(nameof(InverseFisherRSI))]
[BlockHelperDescription(nameof(InverseFisherRSI), Constants.Ru)]
[BlockHelperDescription(nameof(InverseFisherRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class InverseFisherRSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(InverseFisherRSI) + "." + nameof(RSI_Period))]
    [BlockHelperDescription(nameof(InverseFisherRSI) + "." + nameof(RSI_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(InverseFisherRSI) + "." + nameof(RSI_Period), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "25", Step = "1", EditorMin = "3", EditorMax = "25", Name = "RSI_Period")]
    public int RSI_Period { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(InverseFisherRSI) + "." + nameof(MA_Period))]
    [BlockHelperDescription(nameof(InverseFisherRSI) + "." + nameof(MA_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(InverseFisherRSI) + "." + nameof(MA_Period), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "MA_Period")]
    public int MA_Period { get; set; } = 9;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RSI_Period, 3, 25);
        int width = Math.Clamp(MA_Period, 3, 50);
        var output = new double[source.Count];
        Span<double> window = stackalloc double[width];
        double divisor = width * (width + 1) / 2.0;
        double decay = 1 - 2.0 / (period + 1);
        int count = 0, index = 0, unit = 0;
        double previous = 0, gains = 0, losses = 0, value = 0;

        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = double.NaN;
                count = index = unit = 0;
                gains = losses = value = 0;
                continue;
            }

            // Start neutral. A first observation has no preceding change.
            double delta = count == 0 ? 0 : price - previous;
            int shift = 0;
            if (!double.IsFinite(delta))
            {
                delta = price * 0.5 - previous * 0.5;
                shift = 1;
            }
            previous = price;

            // Both EMAs have the same numerator factor, which cancels in
            // RSI. Keep their common scale even through long flat stretches.
            gains *= decay;
            losses *= decay;
            double peak = Math.Max(gains, losses);
            if (peak > 0 && peak < 1e-150)
            {
                gains = Math.ScaleB(gains, 500);
                losses = Math.ScaleB(losses, 500);
                unit = Math.Max(-4000, unit - 500);
            }
            if (delta != 0)
            {
                if (unit != 0 || Math.Abs(delta) > 1e150 || Math.Abs(delta) < 1e-150)
                {
                    int power = Math.ILogB(Math.Abs(delta)) + shift;
                    if (power - unit > 500 || peak == 0)
                    {
                        gains = Math.ScaleB(gains, unit - power);
                        losses = Math.ScaleB(losses, unit - power);
                        unit = power;
                    }
                    delta = Math.ScaleB(delta, shift - unit);
                }
                if (delta > 0) gains += delta;
                else losses -= delta;
                // 0.1 * (RSI - 50). With zero change the ratio stays fixed.
                value = 5 * (gains - losses) / (gains + losses);
            }

            window[index] = value;
            if (++index == width) index = 0;
            if (++count < width) continue;

            // Sum oldest to newest with weights 1..width. Direct summation
            // over at most 50 values avoids drift from a running weighted sum.
            double sum = 0;
            int weight = 1;
            for (int j = index; j < width; j++) sum += weight++ * window[j];
            for (int j = 0; j < index; j++) sum += weight++ * window[j];
            output[i] = Math.Tanh(sum / divisor);
        }
        return output;
    }
}
