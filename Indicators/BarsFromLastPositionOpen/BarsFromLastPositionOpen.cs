using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bars Since Last Entry", "Баров с момента последнего входа")]
[HelperName("Bars Since Last Entry", Language = Constants.En)]
[HelperName("Баров с момента последнего входа", Language = Constants.Ru)]
[BlockDescription(nameof(BarsFromLastPositionOpen))]
[BlockHelperDescription(nameof(BarsFromLastPositionOpen), Constants.Ru)]
[BlockHelperDescription(nameof(BarsFromLastPositionOpen), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarsFromLastPositionOpen : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // A later entry may close first. GetLastPosition keeps that entry even
        // after an older position closes, and excludes entries after this bar.
        var position = positions.GetLastPosition(barNum);
        if (position is null)
            return 0;

        int entry = position.EntryBarNum;
        return entry > barNum ? 0 : (double)barNum - entry;
    }
}
