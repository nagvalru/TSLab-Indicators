using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two Consecutive Losing Long Positions", "Две убыточные длинные позиции подряд")]
[HelperName("Two Consecutive Losing Long Positions", Language = Constants.En)]
[HelperName("Две убыточные длинные позиции подряд", Language = Constants.Ru)]
[BlockDescription(nameof(Last2LossedLongs))]
[BlockHelperDescription(nameof(Last2LossedLongs), Constants.Ru)]
[BlockHelperDescription(nameof(Last2LossedLongs), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Last2LossedLongs : IBar2BoolHandler
{
    public bool Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return false;

        // Entries may overlap. Select by full exit before checking direction or profit.
        IPosition? latest = null;
        IPosition? previous = null;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            if (position.ExitBarNum < 0 || position.ExitBarNum > barNum)
                continue;

            if (IsLater(position, latest))
            {
                previous = latest;
                latest = position;
            }
            else if (IsLater(position, previous))
            {
                previous = position;
            }
        }

        return previous is { IsLong: true } && latest is { IsLong: true }
            && previous.Profit() < 0 && latest.Profit() < 0;
    }

    // Break ties by entry bar, then by order in the closed positions list.
    private static bool IsLater(IPosition candidate, IPosition? other) =>
        other is null || candidate.ExitBarNum > other.ExitBarNum ||
        (candidate.ExitBarNum == other.ExitBarNum && candidate.EntryBarNum >= other.EntryBarNum);
}
