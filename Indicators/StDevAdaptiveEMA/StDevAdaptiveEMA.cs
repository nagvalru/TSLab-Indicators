using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Standard Deviation Adaptive EMA", "EMA с адаптацией по стандартному отклонению")]
[HelperName("Standard Deviation Adaptive EMA", Language = Constants.En)]
[HelperName("EMA с адаптацией по стандартному отклонению", Language = Constants.Ru)]
[BlockDescription(nameof(StDevAdaptiveEMA))]
[BlockHelperDescription(nameof(StDevAdaptiveEMA), Constants.Ru)]
[BlockHelperDescription(nameof(StDevAdaptiveEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StDevAdaptiveEMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod1))]
    [BlockHelperDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod1), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod1), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "60", Step = "1", Name = "StDevPeriod1", NotOptimized = false)]
    public int StDevPeriod1 { get; set; } = 9;

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod2))]
    [BlockHelperDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod2), Constants.Ru)]
    [BlockHelperDescription(nameof(StDevAdaptiveEMA) + "." + nameof(StDevPeriod2), Constants.En)]
    [HandlerParameter(true, "30", Min = "1", Max = "100", Step = "1", Name = "StDevPeriod2", NotOptimized = false)]
    public int StDevPeriod2 { get; set; } = 30;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int p = Math.Clamp(StDevPeriod1, 1, 60);
        int q = Math.Clamp(StDevPeriod2, 1, 100);
        double factor = 2.0 / (p + 1);
        var result = new double[source.Count];
        Span<Moments> first = stackalloc Moments[p];
        Span<Moments> second = stackalloc Moments[q];
        Moments headP = default, headQ = default;
        double level = 0;
        int age = 0;

        for (int i = 0; i < result.Length; i++)
        {
            double value = source[i];
            if (!double.IsFinite(value))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            double a = Deviation(source, i, age, first, ref headP);
            double b = p == q ? a : Deviation(source, i, age, second, ref headQ);
            // The input seeds the first q + 1 bars of each continuous run.
            // A flat denominator holds the previous EMA until variation resumes.
            if (age <= q)
                level = value;
            else if (!double.IsFinite(a) || !double.IsFinite(b))
                level = double.NaN;
            else if (b > 0)
            {
                // A short burst can give the new value a weight above one.
                double weight = factor * (a / b);
                level += weight * (value - level);
            }

            if (!double.IsFinite(level))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }
            result[i] = level;
            age++;
        }
        return result;
    }

    // Split each rolling window into a suffix of the previous group of
    // period bars and a growing prefix of the current group. Build all
    // suffixes once per period. No subtraction of nearly equal variances
    // when a spike leaves the window, and linear time over the full series.
    private static double Deviation(IList<double> input, int i, int age,
        Span<Moments> tail, ref Moments head)
    {
        int period = tail.Length;
        if (period == 1) return 0;
        int prefix = age % period + 1;
        if (prefix == 1)
        {
            head = default;
            if (age > 0)
            {
                Moments group = default;
                for (int n = 1; n < period; n++)
                {
                    group.Add(input[i - n], n);
                    tail[n] = group;
                }
            }
        }

        head.Add(input[i], prefix);
        if (age < period)
            return prefix == 1 ? 0 : Math.Sqrt(head.M2 / (prefix - 1));

        double sum = head.M2;
        int remaining = period - prefix;
        if (remaining > 0)
        {
            ref readonly var earlier = ref tail[remaining];
            double difference = (head.Origin - earlier.Origin) + (head.Mean - earlier.Mean);
            sum += earlier.M2 + difference * difference * prefix * remaining / period;
        }
        return Math.Sqrt(sum / (period - 1));
    }

    // Welford's update relative to a local origin keeps small price changes
    // significant even when the absolute price is large.
    private struct Moments
    {
        public double Origin, Mean, M2;

        public void Add(double value, int count)
        {
            if (count == 1) Origin = value;
            double offset = value - Origin;
            double delta = offset - Mean;
            Mean += delta / count;
            M2 += delta * (offset - Mean);
        }
    }
}
