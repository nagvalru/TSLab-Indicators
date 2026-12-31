using TSLab.Script;

namespace TSLabIndicators;

internal static class LastThreeClosedPositions
{
    // Match LastTwoClosedPositions: when entry and exit bars both tie,
    // a later item in the closed positions list takes precedence.
    private static bool IsLater(IPosition item, int exit, IPosition? other, int otherExit) =>
        exit > otherExit || (exit == otherExit && item.EntryBarNum >= other!.EntryBarNum);

    public static (IPosition? First, IPosition? Second, IPosition? Third) Find(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return default;

        IPosition? first = null, second = null, third = null;
        int firstExit = -1, secondExit = -1, thirdExit = -1;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            int exit = position.ExitBarNum;
            if (exit < 0 || exit > barNum || exit < firstExit)
                continue;

            if (IsLater(position, exit, third, thirdExit))
            {
                (first, firstExit) = (second, secondExit);
                (second, secondExit) = (third, thirdExit);
                (third, thirdExit) = (position, exit);
            }
            else if (IsLater(position, exit, second, secondExit))
            {
                (first, firstExit) = (second, secondExit);
                (second, secondExit) = (position, exit);
            }
            else if (IsLater(position, exit, first, firstExit))
            {
                (first, firstExit) = (position, exit);
            }
        }

        return (first, second, third);
    }
}
