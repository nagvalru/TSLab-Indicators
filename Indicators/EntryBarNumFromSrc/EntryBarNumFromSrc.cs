using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Entry Bar of Last Closed Position", "Номер бара входа в последнюю закрытую позицию")]
[HelperName("Entry Bar of Last Closed Position", Language = Constants.En)]
[HelperName("Номер бара входа в последнюю закрытую позицию", Language = Constants.Ru)]
[BlockDescription(nameof(EntryBarNumFromSrc))]
[BlockHelperDescription(nameof(EntryBarNumFromSrc), Constants.Ru)]
[BlockHelperDescription(nameof(EntryBarNumFromSrc), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EntryBarNumFromSrc : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // A later entry need not be the last position to close. Let TSLab select
        // the closed position for this bar, including ties on the same exit bar.
        var position = positions.GetLastPositionClosed(barNum);
        if (position is null || position.ExitBarNum > barNum)
            return 0;

        // The entry index is absolute within the current calculation, starting at zero.
        return position.EntryBarNum;
    }
}
