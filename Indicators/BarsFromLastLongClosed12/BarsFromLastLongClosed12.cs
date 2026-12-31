using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bars Since Long Exit", "Баров с момента закрытия длинной позиции")]
[HelperName("Bars Since Long Exit", Language = Constants.En)]
[HelperName("Баров с момента закрытия длинной позиции", Language = Constants.Ru)]
[BlockDescription(nameof(BarsFromLastLongClosed12))]
[BlockHelperDescription(nameof(BarsFromLastLongClosed12), Constants.Ru)]
[BlockHelperDescription(nameof(BarsFromLastLongClosed12), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarsFromLastLongClosed12 : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Ask for the last closed long on this bar, even if a short closed later.
        var position = positions.GetLastLongPositionClosed(barNum);
        if (position is null)
            return 0;

        int exit = position.ExitBarNum;
        return exit > barNum ? 0 : (double)barNum - exit;
    }
}
