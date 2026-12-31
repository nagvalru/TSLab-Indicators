using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bars Since Entry", "Баров с момента входа в позицию")]
[HelperName("Bars Since Entry", Language = Constants.En)]
[HelperName("Баров с момента входа в позицию", Language = Constants.Ru)]
[BlockDescription(nameof(BarsFromEntrySrc))]
[BlockHelperDescription(nameof(BarsFromEntrySrc), Constants.Ru)]
[BlockHelperDescription(nameof(BarsFromEntrySrc), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarsFromEntrySrc : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Query the requested bar each time. If the newest position closes,
        // an older position can become the most recent one still open.
        var position = positions.GetLastPositionActive(barNum);
        if (position is null)
            return 0;

        int entry = position.EntryBarNum;
        return entry > barNum ? 0 : (double)barNum - entry;
    }
}
