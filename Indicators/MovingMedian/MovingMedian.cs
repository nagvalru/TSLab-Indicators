using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Moving Median", "Скользящая медиана")]
[HelperName("Moving Median", Language = Constants.En)]
[HelperName("Скользящая медиана", Language = Constants.Ru)]
[BlockDescription(nameof(MovingMedian))]
[BlockHelperDescription(nameof(MovingMedian), Constants.Ru)]
[BlockHelperDescription(nameof(MovingMedian), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MovingMedian : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(MovingMedian) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(MovingMedian) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(MovingMedian) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "7", Max = "30", Step = "1")]
    public int Period { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int count = source.Count;
        var result = new double[count];
        int period = Period;
        if (period <= 0)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        // Preserve the original warm-up. The first median uses bars 2..period+1.
        for (int i = 0; i < Math.Min(count, period); i++) result[i] = source[i];
        if (count <= period) return result;

        var sorted = new double[period];
        for (int j = 0; j < period; j++) sorted[j] = source[j + 1];
        Array.Sort(sorted);
        int middle = period / 2;
        for (int i = period; i < count; i++)
        {
            if (i > period) Replace(sorted, source[i - period], source[i]);
            result[i] = (period & 1) != 0
                ? sorted[middle]
                : Midpoint(sorted[middle - 1], sorted[middle]);
        }
        return result;
    }

    private static double Midpoint(double a, double b)
    {
        double sum = a + b;
        // Finite prices can have a finite midpoint even when their sum overflows.
        return double.IsInfinity(sum) && double.IsFinite(a) && double.IsFinite(b)
            ? a * 0.5 + b * 0.5 : sum * 0.5;
    }

    private static void Replace(double[] sorted, double outgoing, double incoming)
    {
        // Keep one sorted buffer for the entire call. Any matching duplicate can
        // leave. BinarySearch and Sort both order NaN before numbers.
        if (outgoing.Equals(incoming)) return;
        int old = Array.BinarySearch(sorted, outgoing);
        int next = Array.BinarySearch(sorted, incoming);
        if (next < 0) next = ~next;
        if (next > old)
        {
            // Removing the old element also shifts the insertion point left.
            --next;
            Array.Copy(sorted, old + 1, sorted, old, next - old);
        }
        else
        {
            Array.Copy(sorted, next, sorted, next + 1, old - next);
        }
        sorted[next] = incoming;
    }
}
