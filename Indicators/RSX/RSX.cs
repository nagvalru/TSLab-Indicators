using System.Runtime.Intrinsics;
using System.Runtime.InteropServices;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Price momentum (RSX)", "Сила движения цены (RSX)")]
[HelperName("Price momentum (RSX)", Language = Constants.En)]
[HelperName("Сила движения цены (RSX)", Language = Constants.Ru)]
[BlockDescription(nameof(RSX))]
[BlockHelperDescription(nameof(RSX), Constants.Ru)]
[BlockHelperDescription(nameof(RSX), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RSX : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(RSX) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(RSX) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(RSX) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "60", Step = "1", EditorMin = "1", EditorMax = "60", Name = "Length")]
    public int Length { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Length, 1, 60);
        int warmup = Math.Max(5, period - 1);
        double alpha = 3.0 / (period + 2);
        var output = new double[source.Count];
        Span<Vector128<double>> averages = stackalloc Vector128<double>[6];
        var weight = Vector128.Create(alpha);
        int start = 0, unit = 0;
        double previous = 0;

        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // The first observation has no preceding change. A flat stretch
            // still counts toward warm-up and never discards the next move.
            if (i == start)
            {
                averages.Clear();
                previous = price;
                unit = 0;
                output[i] = 50;
                continue;
            }

            double delta = price - previous;
            int shift = 0;
            if (!double.IsFinite(delta))
            {
                // Both inputs are finite, but opposite extremes can overflow.
                delta = price * 0.5 - previous * 0.5;
                shift = 1;
            }
            previous = price;

            if (period == 1)
            {
                output[i] = i - start < warmup || delta == 0 ? 50 : delta > 0 ? 100 : 0;
                continue;
            }

            // Keep both filters in the same binary units. Avoid an absolute
            // price cutoff: changing the quote scale should not change RSX.
            if (delta != 0 && (unit != 0 || Math.Abs(delta) > 1e150 || Math.Abs(delta) < 1e-150))
                delta = Normalize(delta, shift, ref unit, MemoryMarshal.Cast<Vector128<double>, double>(averages));

            // Both filters use the same coefficient. Each lane keeps its
            // own state, one for price changes, one for their magnitudes.
            var pair = Vector128.Create(delta, Math.Abs(delta));
            for (int k = 0; k < averages.Length; k += 2)
            {
                ref var first = ref averages[k];
                ref var second = ref averages[k + 1];
                first += weight * (pair - first);
                second += weight * (first - second);
                // Three passes of EMA + (EMA - EMA of EMA) / 2, the
                // non-adaptive OMA kernel at speed 1, seeded with zero.
                pair = first + 0.5 * (first - second);
            }
            double net = pair[0], gross = pair[1];
            // The correction in each stage can push even the filtered
            // magnitude below zero after an isolated jump.
            // After a very long pause the EMA states can get stuck a few
            // subnormal units above zero, where a ratio is no longer reliable.
            output[i] = i - start < warmup || gross <= 0 || double.IsSubnormal(gross)
                ? 50
                : Math.Clamp(50 * (1 + net / gross), 0, 100);
        }
        return output;
    }

    private static double Normalize(double delta, int shift, ref int unit, Span<double> state)
    {
        int power = Math.ILogB(Math.Abs(delta)) + shift;
        if (Math.Abs(power - unit) > 450)
        {
            double peak = 0;
            foreach (double value in state) peak = Math.Max(peak, Math.Abs(value));
            int next = peak == 0 ? power : Math.Max(power, Math.ILogB(peak) + unit);
            if (next != unit)
            {
                for (int j = 0; j < state.Length; j++)
                    state[j] = Math.ScaleB(state[j], unit - next);
                unit = next;
            }
        }
        return Math.ScaleB(delta, shift - unit);
    }
}
