using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Triangular Moving Average", "Треугольная скользящая средняя")]
[HelperName("Triangular Moving Average", Language = Constants.En)]
[HelperName("Треугольная скользящая средняя", Language = Constants.Ru)]
[BlockDescription(nameof(TriangularMA))]
[BlockHelperDescription(nameof(TriangularMA), Constants.Ru)]
[BlockHelperDescription(nameof(TriangularMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TriangularMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TriangularMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(TriangularMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(TriangularMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", EditorMin = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 20;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(Period, 1, Math.Max(1, source.Count));
        var result = new double[source.Count];
        if (n == 1)
        {
            for (int i = 0; i < result.Length; i++)
                result[i] = double.IsFinite(source[i]) ? source[i] : double.NaN;
            return result;
        }

        // Two trailing SMAs of length n give weights 1, 2, ..., n, ..., 2, 1.
        // Store only the first-stage values that can still affect the second.
        Span<double> means = n <= 256 ? stackalloc double[n] : new double[n];
        Sum prices = default, averages = default;
        int count = 0, slot = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double x = source[i];
            if (!double.IsFinite(x))
            {
                result[i] = double.NaN;
                prices = averages = default;
                count = slot = 0;
                continue;
            }

            // After a gap each stage starts over with just the available values.
            if (count < n)
                count++;
            else
            {
                prices.Add(-source[i - n]);
                averages.Add(-means[slot]);
            }
            prices.Add(x);
            means[slot] = prices.Value / count;
            averages.Add(means[slot]);
            result[i] = averages.Value / count;
            if (++slot == n) slot = 0;
        }
        return result;
    }

    // Neumaier compensation limits loss of precision as prices enter and leave.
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
