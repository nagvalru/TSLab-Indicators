using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Three-Pole Butterworth Filter", "Трёхполюсный фильтр Баттерворта")]
[HelperName("Three-Pole Butterworth Filter", Language = Constants.En)]
[HelperName("Трёхполюсный фильтр Баттерворта", Language = Constants.Ru)]
[BlockDescription(nameof(ThreePoleButterworthFilter))]
[BlockHelperDescription(nameof(ThreePoleButterworthFilter), Constants.Ru)]
[BlockHelperDescription(nameof(ThreePoleButterworthFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ThreePoleButterworthFilter : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Cutoff period", Constants.En)]
    [HelperName("Период среза", Constants.Ru)]
    [BlockDescription(nameof(ThreePoleButterworthFilter) + "." + nameof(CutoffPeriod))]
    [BlockHelperDescription(nameof(ThreePoleButterworthFilter) + "." + nameof(CutoffPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ThreePoleButterworthFilter) + "." + nameof(CutoffPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "70", Step = "1", Name = "CutoffPeriod", NotOptimized = false)]
    public int CutoffPeriod { get; set; } = 15;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];

        double angle = Math.PI / Math.Clamp(CutoffPeriod, 1, 70);
        double radius = Math.Exp(-angle);
        double b = 2 * radius * Math.Cos(Math.Sqrt(3) * angle);
        double c = radius * radius;
        double gain = (1 - b + c) * (1 - c) / 8;
        double feedback2 = -c * (1 + b);
        double feedback3 = c * c;

        int used = 0;
        double x1 = 0, x2 = 0, x3 = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low;
            if (!double.IsFinite(high) || !double.IsFinite(low) || high < low)
            {
                output[i] = double.NaN;
                used = 0;
                continue;
            }

            double x = high * 0.5 + low * 0.5;
            if (used < 4)
            {
                // Preserve the four initial midpoints, also after a data gap.
                output[i] = x;
                used++;
            }
            else
            {
                // All coefficients sum to one. Centering on y[i-1] avoids
                // cancellation between large prices and keeps flat inputs exact.
                double prior = output[i - 1];
                double input = (x - prior) + 3 * ((x1 - prior) + (x2 - prior)) + (x3 - prior);
                double change = gain * input
                    + feedback2 * (output[i - 2] - prior)
                    + feedback3 * (output[i - 3] - prior);
                output[i] = prior + change;
            }
            x3 = x2;
            x2 = x1;
            x1 = x;
        }
        return output;
    }
}
