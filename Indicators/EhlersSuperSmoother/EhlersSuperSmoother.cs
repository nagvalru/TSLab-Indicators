using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Two-Pole SuperSmoother", "Двухполюсный фильтр Элерса (SuperSmoother)")]
[HelperName("Ehlers Two-Pole SuperSmoother", Language = Constants.En)]
[HelperName("Двухполюсный фильтр Элерса (SuperSmoother)", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersSuperSmoother))]
[BlockHelperDescription(nameof(EhlersSuperSmoother), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersSuperSmoother), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersSuperSmoother : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersSuperSmoother) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersSuperSmoother) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersSuperSmoother) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "1", Name = "Period")]
    public int Period { get; set; } = 10;

    [HelperName("Current value only", Constants.En)]
    [HelperName("Только текущее значение", Constants.Ru)]
    [BlockDescription(nameof(EhlersSuperSmoother) + "." + nameof(CurrentOnly))]
    [BlockHelperDescription(nameof(EhlersSuperSmoother) + "." + nameof(CurrentOnly), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersSuperSmoother) + "." + nameof(CurrentOnly), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "CurrentOnly")]
    public bool CurrentOnly { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        bool current = CurrentOnly;
        if (period < (current ? 1 : 2))
            throw new ArgumentOutOfRangeException(nameof(Period));

        // Two-pole SuperSmoother. The gain 1 - 2*a*cos(q) + a*a loses
        // significant digits for long periods. Use the half-angle identity
        // 4*a*(sinh(q/2)^2 + sin(q/2)^2), where a = exp(-q).
        double q = Math.Sqrt(2) * Math.PI / period;
        double a = Math.Exp(-q);
        double sh = Math.Sinh(q * 0.5), sn = Math.Sin(q * 0.5);
        double gain = 4 * a * (sh * sh + sn * sn);
        double decay = a * a;
        int seed = current ? 4 : 2;
        int copied = 0;
        var result = new double[source.Count];
        double previous = 0, output = 0, change = 0;
        int scale = 0;

        for (int i = 0; i < result.Length; i++)
        {
            double value = source[i];
            if (double.IsNaN(value))
            {
                if (current)
                {
                    // A missing midpoint must not poison the remainder of the series.
                    result[i] = double.NaN;
                    copied = 0;
                    previous = output = change = 0;
                    scale = 0;
                    continue;
                }
                value = 0;
            }

            // Scale the input and both states together. Only data already
            // received can change the scale. Even an out-of-range reading
            // on one bar need not destroy a later representable result.
            double magnitude = Math.Abs(value);
            if (scale != 0 || magnitude > 1e270 || magnitude < 1e-250)
            {
                double peak = Math.Max(Math.Abs(previous), Math.Max(Math.Abs(output), Math.Abs(change)));
                int next = magnitude > 1e270 ? -128 : magnitude < 1e-250 ? 128 : 0;
                if (next > scale && peak > 1e210) next = scale;
                if (next != scale)
                {
                    previous = Math.ScaleB(previous, next - scale);
                    output = Math.ScaleB(output, next - scale);
                    change = Math.ScaleB(change, next - scale);
                    scale = next;
                }
            }

            double x = scale == 0 ? value : Math.ScaleB(value, scale);
            if (copied < seed)
            {
                change = x - output;
                output = x;
                result[i] = value;
                copied++;
            }
            else
            {
                double input = current ? x : (previous + x) * 0.5;
                // With c3 = -a^2 and c1 + c2 + c3 = 1, the usual second
                // order recurrence can be evaluated using the last change.
                change = Math.FusedMultiplyAdd(decay, change, gain * (input - output));
                output += change;
                result[i] = scale == 0 ? output : Math.ScaleB(output, -scale);
            }
            previous = x;
        }
        return result;
    }
}
