using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Daily consecutive losses", "Убытков подряд за 1 день")]
[HelperName("Daily consecutive losses", Language = Constants.En)]
[HelperName("Убытков подряд за 1 день", Language = Constants.Ru)]
[BlockDescription(nameof(DailyLossStreak))]
[BlockHelperDescription(nameof(DailyLossStreak), Constants.Ru)]
[BlockHelperDescription(nameof(DailyLossStreak), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DailyLossStreak : ClosedPositionCache, IBar2ValueDoubleHandler
{
    public double Execute(ISecurity source, int barNum)
    {
        ArgumentNullException.ThrowIfNull(source);

        var bars = source.Bars;
        if (barNum < 0 || barNum >= bars.Count)
            return 0d;

        var currentDate = bars[barNum].Date.Date;
        var count = 0;

        // Reuse the built-in block's ordering and cache of closed positions.
        // Check the day even if there has been no new close since yesterday.
        foreach (var position in GetClosedPositions(source, barNum))
        {
            if (position.ExitBar.Date.Date != currentDate || !(position.Profit() <= 0d))
                break;

            count++;
        }

        return count;
    }
}
