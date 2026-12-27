using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Velocity and Acceleration Moving Average (vaMA)", "EMA с поправкой на скорость и ускорение (vaMA)")]
[HelperName("Velocity and Acceleration Moving Average (vaMA)", Language = Constants.En)]
[HelperName("EMA с поправкой на скорость и ускорение (vaMA)", Language = Constants.Ru)]
[BlockDescription(nameof(VaMA))]
[BlockHelperDescription(nameof(VaMA), Constants.Ru)]
[BlockHelperDescription(nameof(VaMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VaMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(VaMA) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(VaMA) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(VaMA) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "14", Min = "0", Max = "30", Step = "1", EditorMin = "0", EditorMax = "30", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 14;

    [HelperName("Double smoothing", Constants.En)]
    [HelperName("Двойное сглаживание", Constants.Ru)]
    [BlockDescription(nameof(VaMA) + "." + nameof(DoubleSmooth))]
    [BlockHelperDescription(nameof(VaMA) + "." + nameof(DoubleSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(VaMA) + "." + nameof(DoubleSmooth), Constants.En)]
    [HandlerParameter(true, "false", Name = "DoubleSmooth", NotOptimized = true)]
    public bool DoubleSmooth { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        int period = Math.Clamp(Length, 1, 30);
        // Keep the author's integer offsets, including zero on short periods.
        int a = period / 4, b = period / 8, c = period / 12;
        double alpha = 2.0 / (period + 1);
        // An EMA of length one is the identity. Period zero would give
        // alpha = 2 and introduce a non-decaying alternating error.
        bool smooth = DoubleSmooth && a > 1;
        double beta = 2.0 / (Math.Max(1, a) + 1);
        Span<double> history = stackalloc double[8]; // Maximum lag is 30 / 4 = 7.
        double ema = 0, second = 0;
        int valid = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                valid = 0;
                output[i] = double.NaN;
                continue;
            }

            // At period 6, a = 1 and b = c = 0. The correction
            // multiplies the EMA increment by 3.5, exactly undoing alpha = 2/7.
            if (period is 1 or 6)
            {
                output[i] = price;
                continue;
            }

            // Start a new independent run after each gap. Until the first
            // complete period, the input feeds the optional second EMA.
            ema = valid == 0 ? price : Blend(ema, price, alpha);
            history[i & 7] = ema;
            double value = price;
            if (++valid >= period)
            {
                double x = history[(i - a) & 7];
                double y = history[(i - b) & 7];
                double z = history[(i - c) & 7];
                // EMA + D1 + D2/2 + D3/6, centered to keep flat input exact.
                value = ema + 2.5 * (ema - x) + (y - ema) + (ema - z) / 6;
                if (!double.IsFinite(value))
                {
                    // Avoid intermediate overflow when the sum is representable.
                    double scaled = ema / 8 + 2.5 * (ema / 8 - x / 8)
                        + (y / 8 - ema / 8) + (ema / 8 - z / 8) / 6;
                    value = scaled * 8;
                }
            }

            if (!double.IsFinite(value))
            {
                output[i] = double.NaN;
                second = double.NaN;
                continue;
            }
            if (smooth)
                value = second = valid == 1 || !double.IsFinite(second)
                    ? value : Blend(second, value, beta);
            output[i] = value;
        }
        return output;
    }

    private static double Blend(double previous, double next, double alpha)
    {
        double delta = next - previous;
        return double.IsFinite(delta)
            ? previous + alpha * delta
            : previous * (1 - alpha) + next * alpha;
    }
}
