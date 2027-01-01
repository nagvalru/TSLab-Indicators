using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Current Trade Turnover", "Денежный оборот по текущему снимку FinInfo")]
[HelperName("Current Trade Turnover", Language = Constants.En)]
[HelperName("Денежный оборот по текущему снимку FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoRtSumVolume))]
[BlockHelperDescription(nameof(FinInfoRtSumVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoRtSumVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoRtSumVolume : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var values = new double[source.Bars.Count];
        if (values.Length == 0)
            return values;

        // SumVolume already contains the turnover. Preserve the amount and currency supplied by the provider.
        if (source.FinInfo?.SumVolume is double turnover)
            Array.Fill(values, turnover);

        return values;
    }
}
