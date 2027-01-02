using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Ultimate Smoother", "Фильтр Элерса Ultimate Smoother")]
[HelperName("Ehlers Ultimate Smoother", Language = Constants.En)]
[HelperName("Фильтр Элерса Ultimate Smoother", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersUltimateSmoother))]
[BlockHelperDescription(nameof(EhlersUltimateSmoother), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersUltimateSmoother), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersUltimateSmoother : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersUltimateSmoother) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersUltimateSmoother) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersUltimateSmoother) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int Period { get; set; } = 20;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 2) throw new ArgumentOutOfRangeException(nameof(Period));

        // Ehlers, The Ultimate Smoother (April 2024). Write the recurrence
        // in changes so that a large price level does not feed rounding
        // error back into the two poles. For c3 = -h and g = 1 - c2 + h,
        // 1-c1 = (1-h)/2 + g/4 and c1-h = (1-h)/2 - g/4.
        double angle = Math.Sqrt(2) * Math.PI / n;
        double a = Math.Exp(-angle), h = a * a;
        double sh = Math.Sinh(.5 * angle), sn = Math.Sin(.5 * angle);
        double quarterGain = a * (sh * sh + sn * sn);
        double halfLoss = a * Math.Sinh(angle);
        double gain = 4 * quarterGain;
        double now = halfLoss + quarterGain, lag = halfLoss - quarterGain;

        var result = new double[source.Count];
        double previous = 0, priorStep = 0, output = 0, change = 0, carry = 0;
        int copied = 0, scale = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                copied = scale = 0;
                previous = priorStep = output = change = carry = 0;
                continue;
            }

            // Scale all state variables together before subtracting extreme
            // values. Only the current and preceding inputs determine scale.
            double magnitude = Math.Abs(value);
            if (scale != 0 || magnitude > 1e270 || magnitude < 1e-250)
            {
                int next = magnitude > 1e270 ? -128 : magnitude < 1e-250 ? 128 : 0;
                if (next > scale)
                {
                    double peak = Math.Max(Math.Max(Math.Abs(previous), Math.Abs(output)),
                        Math.Max(Math.Abs(priorStep), Math.Abs(change)));
                    if (peak > 1e210) next = scale;
                }
                if (next != scale)
                {
                    previous = Math.ScaleB(previous, next - scale);
                    priorStep = Math.ScaleB(priorStep, next - scale);
                    output = Math.ScaleB(output, next - scale);
                    change = Math.ScaleB(change, next - scale);
                    carry = Math.ScaleB(carry, next - scale);
                    scale = next;
                }
            }

            double x = scale == 0 ? value : Math.ScaleB(value, scale);
            double step = x - previous;
            if (copied < 2)
            {
                // Keep the original initialization: two inputs, then filter.
                output = x;
                change = step;
                result[i] = value;
                copied++;
            }
            else if (output == previous && carry == 0 && step == priorStep && step == change)
            {
                // The second difference of a straight line is zero.
                output = x;
                result[i] = value;
            }
            else
            {
                double offset = (previous - output) - carry;
                change = Math.FusedMultiplyAdd(h, change,
                    Math.FusedMultiplyAdd(gain, offset, now * step + lag * priorStep));
                double delta = change + carry;
                double updated = output + delta;
                carry = (output - updated) + delta;
                output = updated;
                result[i] = scale == 0 ? output : Math.ScaleB(output, -scale);
            }
            priorStep = step;
            previous = x;
        }
        return result;
    }
}
