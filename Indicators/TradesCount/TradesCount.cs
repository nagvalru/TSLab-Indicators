using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Trades per Bar", "Число сделок за бар")]
[HelperName("Trades per Bar", Language = Constants.En)]
[HelperName("Число сделок за бар", Language = Constants.Ru)]
[BlockDescription(nameof(TradesCount))]
[BlockHelperDescription(nameof(TradesCount), Constants.Ru)]
[BlockHelperDescription(nameof(TradesCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TradesCount : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // A compressed input can have fewer bars than the script context.
        var result = new double[source.Bars.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = source.GetTrades(i).Count;

        return result;
    }
}
