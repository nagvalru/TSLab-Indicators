using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double Simple Moving Average", "Двойная простая скользящая средняя")]
[HelperName("Double Simple Moving Average", Language = Constants.En)]
[HelperName("Двойная простая скользящая средняя", Language = Constants.Ru)]
[BlockDescription(nameof(DoubleSimpleMA))]
[BlockHelperDescription(nameof(DoubleSimpleMA), Constants.Ru)]
[BlockHelperDescription(nameof(DoubleSimpleMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DoubleSimpleMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(DoubleSimpleMA) + "." + nameof(DsmaPeriod))]
    [BlockHelperDescription(nameof(DoubleSimpleMA) + "." + nameof(DsmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleSimpleMA) + "." + nameof(DsmaPeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "3", Max = "50", Step = "1", Name = "DsmaPeriod", NotOptimized = false)]
    public int DsmaPeriod { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(DsmaPeriod, 3, 50);
        var result = new double[source.Count];
        // Keep only the first-stage means that the second stage still needs.
        Span<double> window = stackalloc double[n];
        double sum = 0, meanSum = 0, first = 0, second = 0;
        int age = 0, slot = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                age = slot = 0;
                sum = meanSum = 0;
                continue;
            }

            // Start both averages on the first valid bar, including after a gap.
            // Every slot is written before the first full-window update.
            if (age < n)
            {
                sum += price;
                first = sum / (age + 1);
                meanSum += first;
                second = meanSum / (age + 1);
            }
            else if (n == 3)
            {
                // Three-bar averages use direct addition in chronological order.
                first = (source[i - 2] + source[i - 1] + price) / 3;
                second = (window[(slot + 1) % 3] + window[(slot + 2) % 3] + first) / 3;
            }
            else
            {
                first += (price - source[i - n]) / n;
                second += (first - window[slot]) / n;
            }

            window[slot] = first;
            if (++slot == n) slot = 0;
            // Keep the first n + 1 inputs. The first corrected reading is on bar n + 2.
            // Adding the difference of the two averages offsets lag on a linear trend.
            result[i] = age <= n ? price : 2 * first - second;
            ++age;
        }
        return result;
    }
}
