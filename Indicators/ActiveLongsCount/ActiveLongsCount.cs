using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Active Long Position Count", "Количество активных длинных позиций")]
[HelperName("Active Long Position Count", Language = Constants.En)]
[HelperName("Количество активных длинных позиций", Language = Constants.Ru)]
[BlockDescription(nameof(ActiveLongsCount))]
[BlockHelperDescription(nameof(ActiveLongsCount), Constants.Ru)]
[BlockHelperDescription(nameof(ActiveLongsCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ActiveLongsCount : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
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
            if (position.IsLong)
                count++;
        }
        return count;
    }
}
