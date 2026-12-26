using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Corrected Moving Average", "Скользящая средняя с поправкой на разброс")]
[HelperName("Corrected Moving Average", Language = Constants.En)]
[HelperName("Скользящая средняя с поправкой на разброс", Language = Constants.Ru)]
[BlockDescription(nameof(CorrectedMA))]
[BlockHelperDescription(nameof(CorrectedMA), Constants.Ru)]
[BlockHelperDescription(nameof(CorrectedMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CorrectedMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(CorrectedMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(CorrectedMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(CorrectedMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "30", Min = "10", Max = "60", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 30;

    [HelperName("Averaging method", Constants.En)]
    [HelperName("Метод расчёта средней", Constants.Ru)]
    [BlockDescription(nameof(CorrectedMA) + "." + nameof(MaMethod))]
    [BlockHelperDescription(nameof(CorrectedMA) + "." + nameof(MaMethod), Constants.Ru)]
    [BlockHelperDescription(nameof(CorrectedMA) + "." + nameof(MaMethod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "4", Step = "1", Name = "MaMethod", NotOptimized = false)]
    public int MaMethod { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(Period, 10, 60);
        int method = MaMethod is >= 0 and <= 4 ? MaMethod : 0;
        var result = new double[source.Count];
        double basis = 0;
        int first = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                first = i + 1;
                basis = 0;
                continue;
            }

            // Preserve the initial zero and exclude that bar from the short windows.
            int age = i - first;
            if (age == 0) continue;
            int length = Math.Min(age, n);
            // Centre the moments on a nearby price. This avoids subtracting two
            // large, nearly equal squares when prices vary by only a few ticks.
            double sum = 0, squares = 0, weighted = 0;
            for (int j = 0; j < length; j++)
            {
                double offset = source[i - j] - price;
                sum += offset;
                squares += offset * offset;
                if (method >= 3) weighted += (length - j) * offset;
            }

            double mean = price + sum / length;
            basis = method switch
            {
                1 => age <= 2 ? price : basis + 2.0 / (n + 1) * (price - basis),
                // Method 2 uses the preceding window, not Wilder's recurrence.
                2 when age < n => 0,
                2 when age > n => mean + (source[i - n] - basis) / n,
                3 => price + 2 * weighted / (length * (length + 1)),
                // The fitted endpoint is 3 WMA - 2 SMA.
                4 => price + (6 * weighted / (length + 1) - 2 * sum) / length,
                _ => mean
            };
            if (age < n)
            {
                result[i] = basis;
                continue;
            }

            // Sample variance, as in TSLab StDev. Subtracting one from the
            // variance itself would lose the entire series at small price scales.
            double variance = Math.Max(0, squares - sum * (sum / n)) / (n - 1);
            double previous = result[i - 1];
            double difference = basis - previous;
            double distanceSquared = difference * difference;
            result[i] = distanceSquared <= variance ? previous
                : variance == 0 ? basis
                : previous + (1 - variance / distanceSquared) * difference;
        }
        return result;
    }
}
