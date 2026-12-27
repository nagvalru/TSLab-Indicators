using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("SMA with Percentage Offset", "SMA с процентным смещением")]
[HelperName("SMA with Percentage Offset", Language = Constants.En)]
[HelperName("SMA с процентным смещением", Language = Constants.Ru)]
[BlockDescription(nameof(PercentOffsetSma))]
[BlockHelperDescription(nameof(PercentOffsetSma), Constants.Ru)]
[BlockHelperDescription(nameof(PercentOffsetSma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PercentOffsetSma : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PercentOffsetSma) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "5", Max = "100", Step = "5")]
    public int Period { get; set; } = 20;

    [HelperName("Offset, %", Constants.En)]
    [HelperName("Отступ, %", Constants.Ru)]
    [BlockDescription(nameof(PercentOffsetSma) + "." + nameof(K))]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(K), Constants.Ru)]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(K), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "100", Step = "1")]
    public int K { get; set; } = 5;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(PercentOffsetSma) + "." + nameof(Sign))]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(Sign), Constants.Ru)]
    [BlockHelperDescription(nameof(PercentOffsetSma) + "." + nameof(Sign), Constants.En)]
    [HandlerParameter(true, "1", Min = "-1", Max = "1", Step = "1")]
    public int Sign { get; set; } = 1;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(Period, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(K);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(K, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(Sign, -1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Sign, 1);

        var result = new double[source.Count];
        double factor = (100 + Sign * K) / 100.0;
        for (int i = 0; i < result.Length; i++)
        {
            // Like SMA, average the available prefix and include the first full window.
            int count = Math.Min(i + 1, Period);
            int start = i + 1 - count;
            double sum = WindowSum(source, start, i, 1);
            // Scale only when the sum overflows but the average may still be finite.
            double mean;
            if (double.IsInfinity(sum))
            {
                // Normalize by the largest magnitude. The mean is bounded by that
                // magnitude even when all observations equal double.MaxValue.
                double max = 0;
                for (int j = start; j <= i; j++) max = Math.Max(max, Math.Abs(source[j]));
                mean = WindowSum(source, start, i, max) / count * max;
            }
            else mean = sum / count;
            result[i] = mean * factor;
        }
        return result;
    }

    // Recompute each short window with compensated summation. A gap or a large
    // outlier cannot affect subsequent windows once it leaves the average.
    private static double WindowSum(IList<double> source, int start, int end, double divisor)
    {
        double sum = 0, correction = 0;
        for (int j = start; j <= end; j++)
        {
            double value = divisor == 1 ? source[j] : source[j] / divisor;
            if (!double.IsFinite(value)) return double.NaN;
            double next = sum + value;
            if (double.IsInfinity(next)) return next;
            correction += Math.Abs(sum) >= Math.Abs(value)
                ? (sum - next) + value
                : (value - next) + sum;
            sum = next;
        }
        return sum + correction;
    }
}
