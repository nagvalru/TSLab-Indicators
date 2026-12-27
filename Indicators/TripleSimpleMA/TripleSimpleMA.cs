using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Triple Simple Moving Average", "Тройная простая скользящая средняя")]
[HelperName("Triple Simple Moving Average", Language = Constants.En)]
[HelperName("Тройная простая скользящая средняя", Language = Constants.Ru)]
[BlockDescription(nameof(TripleSimpleMA))]
[BlockHelperDescription(nameof(TripleSimpleMA), Constants.Ru)]
[BlockHelperDescription(nameof(TripleSimpleMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TripleSimpleMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TripleSimpleMA) + "." + nameof(TsmaPeriod))]
    [BlockHelperDescription(nameof(TripleSimpleMA) + "." + nameof(TsmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(TripleSimpleMA) + "." + nameof(TsmaPeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "TsmaPeriod", NotOptimized = false)]
    public int TsmaPeriod { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(TsmaPeriod, 1, 50);
        var result = new double[source.Count];
        if (n == 1)
        {
            for (int i = 0; i < result.Length; i++)
                result[i] = double.IsFinite(source[i]) ? source[i] : double.NaN;
            return result;
        }

        // All three averages start on the same bar. The first complete
        // third-stage window spans 3*n - 2 prices, including the current one.
        Span<double> first = stackalloc double[n];
        Span<double> second = stackalloc double[n];
        Sum a = default, b = default, c = default;
        int count = 0, slot = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                a = b = c = default;
                count = slot = 0;
                continue;
            }

            // After a gap, overwrite both circular buffers before reading them.
            if (count < n)
                count++;
            else
            {
                a.Add(-source[i - n]);
                b.Add(-first[slot]);
                c.Add(-second[slot]);
            }
            a.Add(price);
            first[slot] = a.Value / count;
            b.Add(first[slot]);
            second[slot] = b.Value / count;
            c.Add(second[slot]);
            result[i] = 3 * (first[slot] - second[slot]) + c.Value / count;
            if (++slot == n) slot = 0;
        }
        return result;
    }

    // Compensate for roundoff as samples enter and leave the window.
    private struct Sum
    {
        private double sum, correction;
        public readonly double Value => sum + correction;

        public void Add(double x)
        {
            double next = sum + x;
            correction += Math.Abs(sum) >= Math.Abs(x)
                ? (sum - next) + x
                : (x - next) + sum;
            sum = next;
        }
    }
}
