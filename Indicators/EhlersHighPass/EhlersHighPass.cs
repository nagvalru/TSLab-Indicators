using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers High-Pass Filter", "Фильтр верхних частот Элерса")]
[HelperName("Ehlers High-Pass Filter", Language = Constants.En)]
[HelperName("Фильтр верхних частот Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersHighPass))]
[BlockHelperDescription(nameof(EhlersHighPass), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersHighPass), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersHighPass : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(EhlersHighPass) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(EhlersHighPass) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersHighPass) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "48", Min = "2", Max = "200", Step = "1", EditorMin = "2")]
    public int Period { get; set; } = 48;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (Period < 2)
            throw new ArgumentOutOfRangeException(nameof(Period));

        // Keep the published 0.707. This form of 1 - alpha avoids division by cos(theta).
        var (sin, cos) = Math.SinCos(0.707 * 2 * Math.PI / Period);
        double b = cos / (1 + sin);
        double k = (1 + b) / 2;
        double gain = k * k;
        var result = new double[source.Count];
        double p1 = 0, p2 = 0, residual = 0, hp = 0;
        double scale = 1;
        for (int i = 0; i < result.Length; i++)
        {
            double value = source[i];
            if (double.IsNaN(value))
                value = 0;

            // Reserve exponent range for differences and filter state on very large inputs.
            if (scale == 1 && Math.Abs(value) > 1e290)
            {
                scale = Math.ScaleB(1, -64);
                p1 *= scale;
                p2 *= scale;
                residual *= scale;
                hp *= scale;
            }
            double x = value * scale;
            if (i >= 2)
            {
                double secondDifference = (x - p1) - (p1 - p2);
                // Factor the repeated pole. residual[t] = hp[t] - b * hp[t-1].
                residual = Math.FusedMultiplyAdd(b, residual, gain * secondDifference);
                hp = Math.FusedMultiplyAdd(b, hp, residual);
            }
            result[i] = hp / scale;
            p2 = p1;
            p1 = x;
        }
        return result;
    }
}
