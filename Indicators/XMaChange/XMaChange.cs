using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Moving Average Change Filter", "Фильтр изменений скользящей средней")]
[HelperName("Moving Average Change Filter", Language = Constants.En)]
[HelperName("Фильтр изменений скользящей средней", Language = Constants.Ru)]
[BlockDescription(nameof(XMaChange))]
[BlockHelperDescription(nameof(XMaChange), Constants.Ru)]
[BlockHelperDescription(nameof(XMaChange), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class XMaChange : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Threshold", Constants.En)]
    [HelperName("Порог", Constants.Ru)]
    [BlockDescription(nameof(XMaChange) + "." + nameof(FilterSize))]
    [BlockHelperDescription(nameof(XMaChange) + "." + nameof(FilterSize), Constants.Ru)]
    [BlockHelperDescription(nameof(XMaChange) + "." + nameof(FilterSize), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "50", Step = "1", Name = "FilterSize", NotOptimized = false)]
    public int FilterSize { get; set; } = 5;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        double threshold = Math.Max(1, FilterSize);
        double previous = double.NaN, level = double.NaN;
        for (int i = 0; i < output.Length; i++)
        {
            double current = source[i];
            if (!double.IsFinite(current))
            {
                output[i] = previous = double.NaN;
                continue;
            }

            // Compare consecutive input values. Small changes never accumulate.
            if (!double.IsFinite(previous))
                level = current;
            else if (Math.Abs(current - previous) >= threshold)
            {
                // A qualifying reversal can still be on the far side of the
                // held level. xMAchange advances that level one threshold in
                // the direction of the input move, even outside the price range.
                if (current > previous && current < level)
                    level += threshold;
                else if (current < previous && current > level)
                    level -= threshold;
                else
                    level = current;
            }
            output[i] = level;
            previous = current;
        }
        return output;
    }
}
