using TSLab.Script;

namespace TSLabIndicators;

internal static class LastTwoClosedPositions
{
    // Entries can overlap. Select both full exits before checking the direction.
    public static (IPosition? Previous, IPosition? Latest) Find(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return default;

        IPosition? latest = null;
        IPosition? previous = null;
        int latestExit = -1, previousExit = -1;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            int exit = position.ExitBarNum;
            if (exit < 0 || exit > barNum || exit < previousExit)
                continue;

            // Prefer a later entry on equal exits. If both bars match,
            // prefer the later item in the closed positions list.
            if (exit > latestExit || (exit == latestExit && position.EntryBarNum >= latest!.EntryBarNum))
            {
                (previous, previousExit) = (latest, latestExit);
                (latest, latestExit) = (position, exit);
            }
            else if (exit > previousExit || position.EntryBarNum >= previous!.EntryBarNum)
            {
                (previous, previousExit) = (position, exit);
            }
        }

        return (previous, latest);
    }
}
