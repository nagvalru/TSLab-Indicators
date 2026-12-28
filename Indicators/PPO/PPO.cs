using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Percentage Price Oscillator (PPO)", "Процентный ценовой осциллятор (PPO)")]
[HelperName("Percentage Price Oscillator (PPO)", Language = Constants.En)]
[HelperName("Процентный ценовой осциллятор (PPO)", Language = Constants.Ru)]
[BlockDescription(nameof(PPO))]
[BlockHelperDescription(nameof(PPO), Constants.Ru)]
[BlockHelperDescription(nameof(PPO), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PPO : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("First EMA period", Constants.En)]
    [HelperName("Период первой EMA", Constants.Ru)]
    [BlockDescription(nameof(PPO) + "." + nameof(Period1))]
    [BlockHelperDescription(nameof(PPO) + "." + nameof(Period1), Constants.Ru)]
    [BlockHelperDescription(nameof(PPO) + "." + nameof(Period1), Constants.En)]
    [HandlerParameter(true, "12", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "Period1", NotOptimized = false)]
    public int Period1 { get; set; } = 12;

    [HelperName("Second EMA period", Constants.En)]
    [HelperName("Период второй EMA", Constants.Ru)]
    [BlockDescription(nameof(PPO) + "." + nameof(Period2))]
    [BlockHelperDescription(nameof(PPO) + "." + nameof(Period2), Constants.Ru)]
    [BlockHelperDescription(nameof(PPO) + "." + nameof(Period2), Constants.En)]
    [HandlerParameter(true, "26", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "Period2", NotOptimized = false)]
    public int Period2 { get; set; } = 26;

    // Match TSLab EMA: the first available value seeds both averages.
    // State belongs to this series and this invocation only.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        double k1 = 2.0 / (Math.Clamp(Period1, 5, 100) + 1);
        double k2 = 2.0 / (Math.Clamp(Period2, 5, 100) + 1);
        double first = 0, second = 0;
        bool seeded = false;
        for (int i = 0; i < output.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = double.NaN;
                seeded = false;
                continue;
            }
            if (!seeded)
            {
                first = second = price;
                seeded = true;
            }
            else
            {
                first = Update(first, price, k1);
                second = Update(second, price, k2);
            }

            // Preserve the parameter order, even when Period1 > Period2.
            // A zero base invalidates the percentage, not either average.
            double diff = first - second;
            output[i] = second == 0 ? double.NaN
                : double.IsFinite(diff) ? (diff / second) * 100
                : (first / second - 1) * 100;
        }
        return output;
    }

    private static double Update(double previous, double price, double weight)
    {
        double delta = price - previous;
        // The difference of two finite values with opposite signs can overflow.
        return double.IsFinite(delta)
            ? previous + weight * delta
            : previous * (1 - weight) + price * weight;
    }
}
