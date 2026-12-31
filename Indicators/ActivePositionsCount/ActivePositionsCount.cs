using System.Linq;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Active Position Count", "Количество активных позиций")]
[HelperName("Active Position Count", Language = Constants.En)]
[HelperName("Количество активных позиций", Language = Constants.Ru)]
[BlockDescription(nameof(ActivePositionsCount))]
[BlockHelperDescription(nameof(ActivePositionsCount), Constants.Ru)]
[BlockHelperDescription(nameof(ActivePositionsCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ActivePositionsCount : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Ask TSLab for this bar on every call. The same bar may be recalculated
        // after another fill, and the current portfolio can differ from past bars.
        return positions.GetActiveForBar(barNum).Count();
    }
}
