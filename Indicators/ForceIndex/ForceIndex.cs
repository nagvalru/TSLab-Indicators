using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Force Index", "Индекс силы")]
[HelperName("Force Index", Language = Constants.En)]
[HelperName("Индекс силы", Language = Constants.Ru)]
[BlockDescription(nameof(ForceIndex))]
[BlockHelperDescription(nameof(ForceIndex), Constants.Ru)]
[BlockHelperDescription(nameof(ForceIndex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[Input(1, TemplateTypes.DOUBLE, false, "Volume")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ForceIndex : IStreamHandler, ITwoSourcesHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ForceIndex) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(ForceIndex) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ForceIndex) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", EditorMin = "1")]
    public int Period { get; set; } = 20;

    public IList<double> Execute(IList<double> price, IList<double> volume)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(volume);
        if (price.Count != volume.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(volume));
        int n = Period;
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(Period));
        if (price.Count == 0) return Array.Empty<double>();

        // Smooth price first. The volume belongs to this bar only and must
        // never change the EMA or carry over into the following bars.
        double alpha = 2.0 / (n + 1.0);
        double ema = double.NaN;
        var result = new double[price.Count];
        for (int i = 0; i < result.Length; ++i)
        {
            double p = price[i];
            if (!double.IsFinite(p))
            {
                result[i] = ema = double.NaN;
                continue;
            }

            // Seed at the first valid price and restart after a price gap.
            double previous = double.IsNaN(ema) ? p : ema;
            double difference = p - previous;
            ema = n == 1 ? p : double.IsFinite(difference)
                ? previous + alpha * difference
                : (1 - alpha) * previous + alpha * p;

            double v = volume[i];
            if (!double.IsFinite(v) || v < 0)
            {
                result[i] = double.NaN;
                continue;
            }

            // Opposite extreme inputs can overflow the subtraction even
            // when the final product is representable with a small volume.
            double change = ema - previous;
            result[i] = double.IsFinite(change) ? change * v : ema * v - previous * v;
        }
        return result;
    }
}
