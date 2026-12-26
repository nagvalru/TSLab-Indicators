using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Elastic Volume Weighted Moving Average", "Эластичная средняя с учётом объёма")]
[HelperName("Elastic Volume Weighted Moving Average", Language = Constants.En)]
[HelperName("Эластичная средняя с учётом объёма", Language = Constants.Ru)]
[BlockDescription(nameof(ElasticVolumeWeightedMA))]
[BlockHelperDescription(nameof(ElasticVolumeWeightedMA), Constants.Ru)]
[BlockHelperDescription(nameof(ElasticVolumeWeightedMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[Input(1, TemplateTypes.DOUBLE, false, "Volume")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ElasticVolumeWeightedMA : IStreamHandler, ITwoSourcesHandler, IDoubleReturns
{
    [HelperName("Volume period", Constants.En)]
    [HelperName("Период объёма", Constants.Ru)]
    [BlockDescription(nameof(ElasticVolumeWeightedMA) + "." + nameof(VolumePeriod))]
    [BlockHelperDescription(nameof(ElasticVolumeWeightedMA) + "." + nameof(VolumePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ElasticVolumeWeightedMA) + "." + nameof(VolumePeriod), Constants.En)]
    [HandlerParameter(true, "30", Min = "10", Max = "100", Step = "5", Name = "VolumePeriod", NotOptimized = false)]
    public int VolumePeriod { get; set; } = 30;

    public IList<double> Execute(IList<double> price, IList<double> volume)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(volume);
        if (volume.Count != price.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(volume));

        int period = Math.Clamp(VolumePeriod, 10, 100);
        var result = new double[price.Count];
        Span<double> tail = stackalloc double[period];
        int age = 0;
        double level = 0, head = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double x = price[i], v = volume[i];
            if (!double.IsFinite(x) || !double.IsFinite(v) || v < 0)
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            // Split the window into two adjacent groups. Rebuild the trailing
            // sums once per period so an expired volume spike cannot leave
            // a rounding residue in later windows. No shared series cache.
            int offset = age % period;
            if (offset == 0)
            {
                head = 0;
                if (age != 0)
                {
                    double sum = 0;
                    for (int j = 1; j < period; j++)
                        tail[j] = sum += volume[i - j];
                }
            }

            head += v;
            if (age == 0)
                level = x;
            else if (v > 0)
            {
                int remaining = period - 1 - offset;
                double total = age < period || remaining == 0 ? head : head + tail[remaining];
                // Until the window fills, use all volumes since the last gap.
                // With zero volume the previous level is carried forward.
                double weight = double.IsFinite(total) ? v / total
                    : ScaledWeight(volume, i, Math.Min(period, age + 1));
                double delta = x - level;
                level = weight == 1 ? x : double.IsFinite(delta)
                    ? level + weight * delta
                    : (1 - weight) * level + weight * x;
            }
            result[i] = level;
            age++;
        }
        return result;
    }

    // Only needed if a sum of finite volumes exceeds double.MaxValue.
    private static double ScaledWeight(IList<double> volume, int last, int count)
    {
        double largest = 0, total = 0;
        for (int j = last - count + 1; j <= last; j++)
            largest = Math.Max(largest, volume[j]);
        for (int j = last - count + 1; j <= last; j++)
            total += volume[j] / largest;
        return (volume[last] / largest) / total;
    }
}
