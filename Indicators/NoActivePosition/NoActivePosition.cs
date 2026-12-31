using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("No Active Position", "Нет активной позиции")]
[HelperName("No Active Position", Language = Constants.En)]
[HelperName("Нет активной позиции", Language = Constants.Ru)]
[BlockDescription(nameof(NoActivePosition))]
[BlockHelperDescription(nameof(NoActivePosition), Constants.Ru)]
[BlockHelperDescription(nameof(NoActivePosition), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class NoActivePosition : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        // A missing source cannot confirm that a new entry is allowed.
        if (barNum < 0 || source?.Positions is not { } positions)
            return false;

        // Always query the requested bar, including repeated calls after a fill.
        return !positions.GetActiveForBar(barNum).Any();
    }
}
