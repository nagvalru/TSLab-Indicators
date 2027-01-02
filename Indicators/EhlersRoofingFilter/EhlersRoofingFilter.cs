using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Roofing Filter", "Фильтр Элерса (Roofing Filter)")]
[HelperName("Ehlers Roofing Filter", Language = Constants.En)]
[HelperName("Фильтр Элерса (Roofing Filter)", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersRoofingFilter))]
[BlockHelperDescription(nameof(EhlersRoofingFilter), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersRoofingFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersRoofingFilter : IStreamHandler
{
    [HelperName("High-pass period", Constants.En)]
    [HelperName("Период ВЧ-фильтра", Constants.Ru)]
    [BlockDescription(nameof(EhlersRoofingFilter) + "." + nameof(HPPeriod))]
    [BlockHelperDescription(nameof(EhlersRoofingFilter) + "." + nameof(HPPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersRoofingFilter) + "." + nameof(HPPeriod), Constants.En)]
    [HandlerParameter(true, "48", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int HPPeriod { get; set; } = 48;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(EhlersRoofingFilter) + "." + nameof(SSPeriod))]
    [BlockHelperDescription(nameof(EhlersRoofingFilter) + "." + nameof(SSPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersRoofingFilter) + "." + nameof(SSPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int SSPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (HPPeriod < 2) throw new ArgumentOutOfRangeException(nameof(HPPeriod));
        if (SSPeriod < 2) throw new ArgumentOutOfRangeException(nameof(SSPeriod));

        // Ehlers' two-pole high-pass filter. b = 1 - alpha, with no division by cos(theta).
        var (sin, cos) = Math.SinCos(0.707 * 2 * Math.PI / HPPeriod);
        double b = cos / (1 + sin);
        double k = (1 + b) / 2;
        double gain = k * k;

        // SuperSmoother. Evaluate 1 - 2*a*cos(q) + a*a without cancellation for long periods.
        double q = Math.Sqrt(2) * Math.PI / SSPeriod;
        double a = Math.Exp(-q);
        double halfSin = Math.Sin(q / 2);
        double weight = (1 - a) * (1 - a) + 4 * a * halfSin * halfSin;
        double decay = a * a;
        var result = new double[source.Count];
        double x1 = 0, x2 = 0, residual = 0, hp = 0, delta = 0, y = 0;
        double scale = 1;
        for (int i = 0; i < result.Length; i++)
        {
            double value = source[i];
            if (double.IsNaN(value)) value = 0;

            // Reserve exponent range for intermediate differences without looking ahead.
            if (scale == 1 && Math.Abs(value) > 1e290)
            {
                scale = Math.ScaleB(1, -64);
                x1 *= scale;
                x2 *= scale;
                residual *= scale;
                hp *= scale;
                delta *= scale;
                y *= scale;
            }
            double x = value * scale;
            // Both filters start at zero on the first two bars.
            if (i >= 2)
            {
                double previous = hp;
                double change = (x - x1) - (x1 - x2);
                // Factor the repeated pole: residual[t] = hp[t] - b * hp[t-1].
                residual = Math.FusedMultiplyAdd(b, residual, gain * change);
                hp = Math.FusedMultiplyAdd(b, hp, residual);

                // Store the first difference of the output to avoid subtracting two
                // nearly equal previous outputs at very large smoothing periods.
                double average = (hp + previous) * 0.5;
                delta = Math.FusedMultiplyAdd(decay, delta, weight * (average - y));
                y += delta;
            }
            result[i] = y / scale;
            x2 = x1;
            x1 = x;
        }
        return result;
    }
}
