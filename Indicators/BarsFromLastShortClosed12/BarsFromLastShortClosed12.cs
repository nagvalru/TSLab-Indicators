using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Bars Since Short Exit", "Баров с момента закрытия короткой позиции")]
[HelperName("Bars Since Short Exit", Language = Constants.En)]
[HelperName("Баров с момента закрытия короткой позиции", Language = Constants.Ru)]
[BlockDescription(nameof(BarsFromLastShortClosed12))]
[BlockHelperDescription(nameof(BarsFromLastShortClosed12), Constants.Ru)]
[BlockHelperDescription(nameof(BarsFromLastShortClosed12), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarsFromLastShortClosed12 : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // Use only short positions fully closed by this bar. Partial exits and long exits do not reset the count.
        var position = positions.GetLastShortPositionClosed(barNum);
        if (position is null)
            return 0;

        // The exit bar itself has age zero. There is no elapsed time before that bar.
        int exit = position.ExitBarNum;
        return exit > barNum ? 0 : (double)barNum - exit;
    }
}
