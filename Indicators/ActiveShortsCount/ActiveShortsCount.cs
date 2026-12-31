using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Active Short Position Count", "Количество активных коротких позиций")]
[HelperName("Active Short Position Count", Language = Constants.En)]
[HelperName("Количество активных коротких позиций", Language = Constants.Ru)]
[BlockDescription(nameof(ActiveShortsCount))]
[BlockHelperDescription(nameof(ActiveShortsCount), Constants.Ru)]
[BlockHelperDescription(nameof(ActiveShortsCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ActiveShortsCount : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Ask TSLab for this bar on every call. The same bar may be recalculated
        // after another fill, and the current portfolio can differ from past bars.
        int count = 0;
        foreach (var position in positions.GetActiveForBar(barNum))
        {
            // Increasing the size of one position does not create another one.
            if (position.IsShort)
                count++;
        }
        return count;
    }
}
