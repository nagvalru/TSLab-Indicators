using System.Linq;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Total Position Count", "Количество всех позиций")]
[HelperName("Total Position Count", Language = Constants.En)]
[HelperName("Количество всех позиций", Language = Constants.Ru)]
[BlockDescription(nameof(AllPositionsCount))]
[BlockHelperDescription(nameof(AllPositionsCount), Constants.Ru)]
[BlockHelperDescription(nameof(AllPositionsCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AllPositionsCount : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // The unfiltered list may already contain an order's next-bar position.
        // Query the bar explicitly and keep closed positions even when none remain open.
        return positions.GetClosedOrActiveForBar(barNum).Count();
    }
}
