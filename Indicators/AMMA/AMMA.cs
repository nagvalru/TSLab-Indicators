using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Modified Moving Average", "Модифицированная скользящая средняя")]
[HelperName("Modified Moving Average", Language = Constants.En)]
[HelperName("Модифицированная скользящая средняя", Language = Constants.Ru)]
[BlockDescription(nameof(AMMA))]
[BlockHelperDescription(nameof(AMMA), Constants.Ru)]
[BlockHelperDescription(nameof(AMMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AMMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AMMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(AMMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(AMMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "25", Min = "10", Max = "50", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 25;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var result = new double[source.Count];
        if (result.Length == 0) return result;
        result[0] = source[0];
        if (result.Length == 1) return result;

        // The second sample seeds the recurrence independently of the first.
        result[1] = source[1];
        int period = Math.Max(1, Period);
        for (int i = 2; i < result.Length; ++i)
        {
            // Keep the original operation order to preserve rounding.
            result[i] = ((period - 1) * result[i - 1] + source[i]) / period;
        }
        return result;
    }
}
