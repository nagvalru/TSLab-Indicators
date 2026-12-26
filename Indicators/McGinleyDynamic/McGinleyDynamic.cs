using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("McGinley Dynamic", "Динамическая средняя Макгинли")]
[HelperName("McGinley Dynamic", Language = Constants.En)]
[HelperName("Динамическая средняя Макгинли", Language = Constants.Ru)]
[BlockDescription(nameof(McGinleyDynamic))]
[BlockHelperDescription(nameof(McGinleyDynamic), Constants.Ru)]
[BlockHelperDescription(nameof(McGinleyDynamic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class McGinleyDynamic : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(McGinleyDynamic) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(McGinleyDynamic) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(McGinleyDynamic) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "15", Min = "6", Max = "30", Step = "1", EditorMin = "6", EditorMax = "30", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 15;

    [HelperName("Power", Constants.En)]
    [HelperName("Степень", Constants.Ru)]
    [BlockDescription(nameof(McGinleyDynamic) + "." + nameof(Power))]
    [BlockHelperDescription(nameof(McGinleyDynamic) + "." + nameof(Power), Constants.Ru)]
    [BlockHelperDescription(nameof(McGinleyDynamic) + "." + nameof(Power), Constants.En)]
    [HandlerParameter(true, "4", Min = "1", Max = "5", Step = "1", EditorMin = "1", EditorMax = "5", Name = "Power", NotOptimized = false)]
    public int Power { get; set; } = 4;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        int length = Math.Clamp(Length, 6, 30);
        int power = Math.Clamp(Power, 1, 5);
        int start = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price) || price <= 0)
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Preserve the two initial prices of each uninterrupted segment.
            if (i - start < 2)
            {
                result[i] = price;
                continue;
            }

            double prev = result[i - 1];
            double ratio = prev / price;
            if (price > prev)
            {
                // Factor out one ratio before taking the power. Even if
                // prev / price underflows, at Power = 1 the step is finite.
                double step = prev * Math.Pow(ratio, power - 1) / length;
                result[i] = Math.Min(price, prev + step * ((price - prev) / price));
            }
            else
            {
                // Cap the weight at 1. A sudden fall must never send a
                // positive average below the price or through zero.
                double weight = Math.Pow(ratio, power) / length;
                result[i] = weight >= 1 ? price : prev + weight * (price - prev);
            }
        }
        return result;
    }
}
