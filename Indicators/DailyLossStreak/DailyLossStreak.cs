using System.ComponentModel;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Position")]
[HelperName("Daily consecutive losses", Language = "en-us")]
[HelperName("Убытков подряд за 1 день", Language = "ru-ru")]
[Description(
    "Считает подряд закрытые убыточные и нулевые позиции за текущий календарный день. " +
    "Как у штатного блока «Убытков подряд», позиция с Profit() <= 0 продолжает серию, " +
    "а прибыльная позиция прерывает её. День определяется по времени свечей инструмента. " +
    "При смене даты серия начинается заново; если свечи в 00:00 нет, сброс виден на первой свече нового дня. " +
    "Позиция, открытая накануне, учитывается в день закрытия. Вход: SECURITY. Выход: DOUBLE.")]
[HelperDescription(
    "Counts consecutive closed positions with Profit() <= 0 in the current chart day. " +
    "A profitable position or a calendar-date change resets the streak. " +
    "Uses instrument bar timestamps; overnight positions belong to their closing day.",
    Language = "en-us")]
[HelperDescription(
    "Считает подряд закрытые позиции с Profit() <= 0 за текущий день по времени графика. " +
    "Прибыльная позиция и смена календарной даты обнуляют серию. " +
    "Переходящая позиция учитывается в день закрытия.",
    Language = "ru-ru")]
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
