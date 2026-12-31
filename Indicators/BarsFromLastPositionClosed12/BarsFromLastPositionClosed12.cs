using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bars Since Exit", "Баров с момента закрытия позиции")]
[HelperName("Bars Since Exit", Language = Constants.En)]
[HelperName("Баров с момента закрытия позиции", Language = Constants.Ru)]
[BlockDescription(nameof(BarsFromLastPositionClosed12))]
[BlockHelperDescription(nameof(BarsFromLastPositionClosed12), Constants.Ru)]
[BlockHelperDescription(nameof(BarsFromLastPositionClosed12), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarsFromLastPositionClosed12 : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Use the latest full exit on this bar, regardless of trade direction.
        var position = positions.GetLastPositionClosed(barNum);
        if (position is null)
            return 0;

        int exit = position.ExitBarNum;
        return exit > barNum ? 0 : (double)barNum - exit;
    }
}
