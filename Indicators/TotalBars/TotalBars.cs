using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Total Bars", "Всего баров")]
[HelperName("Total Bars", Language = Constants.En)]
[HelperName("Всего баров", Language = Constants.Ru)]
[BlockDescription(nameof(TotalBars))]
[BlockHelperDescription(nameof(TotalBars), Constants.Ru)]
[BlockHelperDescription(nameof(TotalBars), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TotalBars : IStreamHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Take one snapshot of the history length for this calculation.
        // On a later run the new total applies to earlier bars as well.
        int count = source.Bars.Count;
        var result = new double[count];
        Array.Fill(result, (double)count);
        return result;
    }
}
