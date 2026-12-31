using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Is This Position Active? (1/0)", "Эта позиция активна? (1/0)")]
[HelperName("Is This Position Active? (1/0)", Language = Constants.En)]
[HelperName("Эта позиция активна? (1/0)", Language = Constants.Ru)]
[BlockDescription(nameof(PosIsActive))]
[BlockHelperDescription(nameof(PosIsActive), Constants.Ru)]
[BlockHelperDescription(nameof(PosIsActive), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PosIsActive : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    public double Execute(IPosition? position, int barNum)
    {
        // Use the supplied position only. Another entry on the same instrument
        // does not change this output. A closed position can be active on a past bar.
        return barNum >= 0 && position != null && position.IsActiveForBar(barNum) ? 1d : 0d;
    }
}
