using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Last Closed Position Size in Lots", "Размер последней закрытой позиции в лотах")]
[HelperName("Last Closed Position Size in Lots", Language = Constants.En)]
[HelperName("Размер последней закрытой позиции в лотах", Language = Constants.Ru)]
[BlockDescription(nameof(LotsInLastTrade))]
[BlockHelperDescription(nameof(LotsInLastTrade), Constants.Ru)]
[BlockHelperDescription(nameof(LotsInLastTrade), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LotsInLastTrade : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        var position = positions.GetLastPositionClosed(barNum);
        if (position is null)
            return 0;

        // Read the final quantity directly, including on a break-even exit.
        int exit = position.ExitBarNum;
        return exit >= 0 && exit <= barNum ? System.Math.Abs(position.Shares) : 0;
    }
}
