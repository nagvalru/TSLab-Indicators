using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Position Exit Price", "Цена выхода из позиции")]
[HelperName("Position Exit Price", Language = Constants.En)]
[HelperName("Цена выхода из позиции", Language = Constants.Ru)]
[BlockDescription(nameof(ExitPrice))]
[BlockHelperDescription(nameof(ExitPrice), Constants.Ru)]
[BlockHelperDescription(nameof(ExitPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION, Name = "POSITIONSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExitPrice : IPosition2Double
{
    // A visual entry block supplies the active position. On its full exit the
    // input may already be null or refer to a replacement on the same bar.
    private IPosition? previous;
    private IPosition? current;
    private int lastBar = -1;

    public double Execute(IPosition position, int barNum)
    {
        if (barNum < 0)
        {
            previous = current = null;
            lastBar = -1;
            return 0;
        }

        // Retain the previous bar across repeated calls on the current bar.
        // Never carry it over a gap, a rewind or the start of a new history.
        if (barNum != lastBar)
        {
            previous = barNum > 0 && lastBar == barNum - 1 ? current : null;
            lastBar = barNum;
        }
        current = position;

        if (previous is { IsActive: false } && previous.ExitBarNum == barNum)
            return previous.ExitPrice;

        // A caller may also supply a closed position directly. Read the final
        // fill only once its exit has occurred, never the price of a partial exit.
        if (position is null || position.IsActive)
            return 0;

        int exit = position.ExitBarNum;
        return exit >= 0 && exit <= barNum ? position.ExitPrice : 0;
    }
}
