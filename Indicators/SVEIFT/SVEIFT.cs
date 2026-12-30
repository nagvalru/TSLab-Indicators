using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Smoothed Inverse Fisher RSI", "Сглаженный RSI с обратным преобразованием Фишера")]
[HelperName("Smoothed Inverse Fisher RSI", Language = Constants.En)]
[HelperName("Сглаженный RSI с обратным преобразованием Фишера", Language = Constants.Ru)]
[BlockDescription(nameof(SVEIFT))]
[BlockHelperDescription(nameof(SVEIFT), Constants.Ru)]
[BlockHelperDescription(nameof(SVEIFT), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SVEIFT : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(SVEIFT) + "." + nameof(RSI_Period))]
    [BlockHelperDescription(nameof(SVEIFT) + "." + nameof(RSI_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(SVEIFT) + "." + nameof(RSI_Period), Constants.En)]
    [HandlerParameter(true, "4", Min = "3", Max = "25", Step = "1", EditorMin = "3", EditorMax = "25", Name = "RSI_Period")]
    public int RSI_Period { get; set; } = 4;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(SVEIFT) + "." + nameof(MA_Period))]
    [BlockHelperDescription(nameof(SVEIFT) + "." + nameof(MA_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(SVEIFT) + "." + nameof(MA_Period), Constants.En)]
    [HandlerParameter(true, "4", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "MA_Period")]
    public int MA_Period { get; set; } = 4;

    // Each two-bar average has weights (2 + z)/3, where z delays a value
    // by one bar. Expand the weighted sum of powers 1..10 with coefficients
    // 5,4,3,2,1,1,1,1,1,1. The common divisor 20*3^10 cancels in RSI.
    private static ReadOnlySpan<double> Weights =>
        [398902, 397115, 199098, 103641, 51924, 21627, 6843, 1563, 243, 23, 1];

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RSI_Period, 3, 25);
        int width = Math.Clamp(MA_Period, 3, 50);
        double decay = (period - 1.0) / (period + 1);
        var output = new double[source.Count];
        var weights = Weights;
        Span<double> changes = stackalloc double[weights.Length];
        double previous = 0, gains = 0, losses = 0, centered = 0, ema = 0, second = 0;
        int count = 0, unit = 0;

        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = double.NaN;
                count = 0;
                continue;
            }
            if (count == 0)
            {
                // Extend the first price to the left: all earlier changes are zero.
                changes.Clear();
                previous = price;
                gains = losses = centered = ema = second = 0;
                unit = 0;
            }

            // Filtering changes directly avoids subtracting two rounded price levels.
            double delta = price - previous;
            int shift = 0;
            if (!double.IsFinite(delta))
            {
                delta = price * 0.5 - previous * 0.5;
                shift = 1;
            }
            previous = price;
            if (delta != 0 && (unit != 0 || Math.Abs(delta) > 1e150 || Math.Abs(delta) < 1e-150))
            {
                // Use the same binary unit for the filter and both sides of RSI.
                int power = Math.ILogB(Math.Abs(delta)) + shift;
                if (power - unit > 500 || (power - unit < -500 &&
                    Math.Max(gains, losses) < 1e-150 && !changes.ContainsAnyExcept(0.0)))
                {
                    int offset = unit - power;
                    if ((gains != 0 || losses != 0) && offset > 500) offset = 500;
                    gains = Math.ScaleB(gains, offset);
                    losses = Math.ScaleB(losses, offset);
                    for (int k = 0; k < changes.Length; k++)
                        changes[k] = Math.ScaleB(changes[k], offset);
                    unit -= offset;
                }
                delta = Math.ScaleB(delta, shift - unit);
            }

            changes[..^1].CopyTo(changes[1..]);
            changes[0] = delta;
            double movement = 0;
            for (int k = 0; k < changes.Length; k++)
                movement += changes[k] * weights[k];

            // TSLab RSI uses alpha=2/(period+1). The common multiplier drops
            // out. Preserve the ratio during a flat stretch, even after underflow.
            gains *= decay;
            losses *= decay;
            if (movement != 0)
            {
                if (movement > 0) gains += movement;
                else losses -= movement;
                centered = 5 * (gains - losses) / (gains + losses);
            }

            // Seed both EMAs with progressive means, then use a fixed period.
            double alpha = ++count <= width ? 1.0 / count : 2.0 / (width + 1);
            ema += alpha * (centered - ema);
            second += alpha * (ema - second);
            output[i] = 50 * (1 + Math.Tanh(2 * ema - second));
        }
        return output;
    }
}
