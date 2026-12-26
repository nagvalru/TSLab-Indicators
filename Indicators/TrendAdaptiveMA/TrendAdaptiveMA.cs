using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Trend-Adaptive Moving Average", "Средняя с адаптивным периодом")]
[HelperName("Trend-Adaptive Moving Average", Language = Constants.En)]
[HelperName("Средняя с адаптивным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(TrendAdaptiveMA))]
[BlockHelperDescription(nameof(TrendAdaptiveMA), Constants.Ru)]
[BlockHelperDescription(nameof(TrendAdaptiveMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrendAdaptiveMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Initial period", Constants.En)]
    [HelperName("Начальный период", Constants.Ru)]
    [BlockDescription(nameof(TrendAdaptiveMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(TrendAdaptiveMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendAdaptiveMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "50", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 20;

    [HelperName("Averaging method", Constants.En)]
    [HelperName("Метод расчёта средней", Constants.Ru)]
    [BlockDescription(nameof(TrendAdaptiveMA) + "." + nameof(Method))]
    [BlockHelperDescription(nameof(TrendAdaptiveMA) + "." + nameof(Method), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendAdaptiveMA) + "." + nameof(Method), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "5", Step = "1", Name = "Method", NotOptimized = false)]
    public int Method { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The decision always needs two preceding bars, including on the first update.
        int initial = Math.Clamp(Period, 2, 50);
        int method = Method;
        int length = initial;
        int start = 0;
        int previousLength = 0;
        double previousGap = 0;
        var line = new double[source.Count];

        for (int i = 0; i < line.Length; ++i)
        {
            double current = source[i];
            if (!double.IsFinite(current))
            {
                line[i] = double.NaN;
                start = i + 1;
                previousLength = 0;
                length = initial;
                continue;
            }
            if (i - start < initial)
            {
                line[i] = current;
                continue;
            }

            line[i] = Average(source, line, method, i, start, length);
            if (initial == 2) continue; // Both possible adjustments would give 2.

            // Compare both prior bars at today's length, without changing the saved
            // line. For recursive methods their earlier state is the actual output.
            double earlier = source[i - 2];
            double later = source[i - 1];
            // If the length has not changed, the last comparison and the last
            // output already contain the required values at precisely this length.
            bool reuse = previousLength == length;
            double oldGap = reuse ? previousGap
                : earlier - Average(source, line, method, i - 2, start, length);
            double newGap = later - (reuse ? line[i - 1]
                : Average(source, line, method, i - 1, start, length));
            previousLength = length;
            previousGap = newGap;

            // A strict change of sign overrides a shortening. A touch is not a cross.
            // Neither decision changes the reading already computed for this bar.
            if ((oldGap < 0 && newGap > 0) || (oldGap > 0 && newGap < 0))
                length = initial;
            else if ((later > earlier && newGap > oldGap) || (later < earlier && newGap < oldGap))
                length = Math.Max(2, length - 1);
        }
        return line;
    }

    private static double Average(IList<double> x, double[] y, int method, int i, int start, int n)
    {
        int age = i - start;
        // The two comparison windows can be shorter at the start of a segment.
        // In that case the window methods omit the very first price.
        int size = Math.Min(age, n);
        double total = 0;
        switch (method)
        {
            case 1:
                return age <= 2 ? x[i] : y[i - 1] + 2.0 / (n + 1) * (x[i] - y[i - 1]);
            case 2 when age < n:
                return 0;
            case 2 when age > n:
                // The smoothed variant uses the preceding n inputs and one saved value.
                for (int j = 1; j <= n; ++j) total += x[i - j];
                return (total - y[i - 1] + x[i]) / n;
            case 3:
                for (int j = 1; j <= size; ++j) total += j * x[i - size + j];
                return total / (size * (size + 1) / 2);
            case 4:
                // Regression endpoint weights. Preserve summation order because
                // rounding close to a crossing can affect all subsequent lengths.
                double centre = (size + 1) / 3.0;
                for (int j = size; j > 0; --j) total += (j - centre) * x[i - size + j];
                return total * 6 / (size * (size + 1));
            case 5:
                // Regularized EMA with a fixed regularization coefficient of one.
                if (age <= 3) return x[i];
                double last = y[i - 1];
                return (3 * last + 2.0 / (n + 1) * (x[i] - last) - y[i - 2]) / 2;
            default:
                // Simple average, also the initial value for method 2.
                for (int j = 0; j < size; ++j) total += x[i - j];
                return total / size;
        }
    }
}
