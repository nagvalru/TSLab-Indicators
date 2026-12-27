using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("One More Average (OMA)", "Скользящая средняя OMA")]
[HelperName("One More Average (OMA)", Language = Constants.En)]
[HelperName("Скользящая средняя OMA", Language = Constants.Ru)]
[BlockDescription(nameof(OMA))]
[BlockHelperDescription(nameof(OMA), Constants.Ru)]
[BlockHelperDescription(nameof(OMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class OMA : IHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(OMA) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 15;

    [HelperName("Speed", Constants.En)]
    [HelperName("Скорость", Constants.Ru)]
    [BlockDescription(nameof(OMA) + "." + nameof(Speed))]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(Speed), Constants.Ru)]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(Speed), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "-1.5", Max = "10", Step = "0.1", EditorMin = "-1.5", EditorMax = "10", Name = "Speed", NotOptimized = false)]
    public double Speed { get; set; } = 0.5;

    [HelperName("Adaptive period", Constants.En)]
    [HelperName("Адаптивный период", Constants.Ru)]
    [BlockDescription(nameof(OMA) + "." + nameof(ERadaptive))]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(ERadaptive), Constants.Ru)]
    [BlockHelperDescription(nameof(OMA) + "." + nameof(ERadaptive), Constants.En)]
    [HandlerParameter(true, "false", Name = "ERadaptive", NotOptimized = true)]
    public bool ERadaptive { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int length = Math.Clamp(Length, 1, 50);
        double speed = double.IsFinite(Speed) ? Math.Clamp(Speed, -1.5, 10) : 0.5;
        // The adaptive lookback is ceil(2.5 * Length), at most 125 bars.
        int window = (5 * length + 1) / 2;
        var result = new double[source.Count];
        Span<double> averages = stackalloc double[6];
        int first = 0;
        double scale = 1;
        for (int i = 0; i < result.Length; i++)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                first = i + 1;
                scale = 1;
                continue;
            }

            // Leave room for sums of distances and differences of opposite signs.
            if (scale == 1 && Math.Abs(value) > 1e300)
            {
                scale = 1.0 / 1024;
                if (i > first)
                    for (int j = 0; j < averages.Length; j++) averages[j] *= scale;
            }
            double x = value * scale;
            // Seed every EMA from the first valid price after a gap. Zero is a valid input.
            if (i == first || length == 1)
            {
                averages.Fill(x);
                result[i] = value;
                continue;
            }

            double period = length;
            if (ERadaptive)
            {
                int available = i - first;
                int left = i - Math.Min(available, window);
                // OMA measures each deviation from the current input, unlike Kaufman's ER.
                double distance = Math.Abs(x - source[left] * scale);
                double noise = 1e-11 * scale;
                for (int j = i - 1; j > left; j--)
                    noise += Math.Abs(x - source[j] * scale);

                period = length * (0.5 + 2.0 * (distance / noise));
                // Use the available history only during warm-up.
                if (available < window) period = Math.Min(period, available);
            }

            double alpha = (2 + speed) / (1 + speed + period);
            if (period == 1)
            {
                averages.Fill(x);
                result[i] = value;
                continue;
            }
            // Three stages of 1.5 * EMA(input) - 0.5 * EMA(EMA(input)).
            // Store only the six current EMA values and preserve constant inputs exactly.
            for (int k = 0; k < averages.Length; k += 2)
            {
                averages[k] += alpha * (x - averages[k]);
                averages[k + 1] += alpha * (averages[k] - averages[k + 1]);
                x = averages[k] + 0.5 * (averages[k] - averages[k + 1]);
            }
            result[i] = x / scale;
        }
        return result;
    }
}
