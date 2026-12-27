using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Two-Pole Butterworth Filter", "Двухполюсный фильтр Баттерворта")]
[HelperName("Two-Pole Butterworth Filter", Language = Constants.En)]
[HelperName("Двухполюсный фильтр Баттерворта", Language = Constants.Ru)]
[BlockDescription(nameof(TwoPoleButterworthFilter))]
[BlockHelperDescription(nameof(TwoPoleButterworthFilter), Constants.Ru)]
[BlockHelperDescription(nameof(TwoPoleButterworthFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TwoPoleButterworthFilter : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Cutoff period", Constants.En)]
    [HelperName("Период среза", Constants.Ru)]
    [BlockDescription(nameof(TwoPoleButterworthFilter) + "." + nameof(CutoffPeriod))]
    [BlockHelperDescription(nameof(TwoPoleButterworthFilter) + "." + nameof(CutoffPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoPoleButterworthFilter) + "." + nameof(CutoffPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "70", Step = "1", Name = "CutoffPeriod", NotOptimized = false)]
    public int CutoffPeriod { get; set; } = 15;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];

        double angle = Math.Sqrt(2) * Math.PI / Math.Clamp(CutoffPeriod, 1, 70);
        double radius = Math.Exp(-angle);
        double b = 2 * radius * Math.Cos(angle);
        double c = radius * radius;
        double gain = (1 - b + c) / 4;

        int used = 0;
        double x1 = 0, x2 = 0;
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
                double input = (x - prior) + 2 * (x1 - prior) + (x2 - prior);
                double change = gain * input + c * (prior - output[i - 2]);
                output[i] = prior + change;
            }
            x2 = x1;
            x1 = x;
        }
        return output;
    }
}
