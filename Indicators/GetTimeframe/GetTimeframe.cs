using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Estimated Timeframe", "Оценка таймфрейма")]
[HelperName("Estimated Timeframe", Language = Constants.En)]
[HelperName("Оценка таймфрейма", Language = Constants.Ru)]
[BlockDescription(nameof(GetTimeframe))]
[BlockHelperDescription(nameof(GetTimeframe), Constants.Ru)]
[BlockHelperDescription(nameof(GetTimeframe), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class GetTimeframe : IBar2DoubleHandler
{
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var output = new double[bars.Count];
        if (output.Length < 4)
            return output;

        // Only the first four opening times participate. Never backfill bars 0..2.
        double size = Estimate(bars[0].Date, bars[1].Date, bars[2].Date, bars[3].Date);
        Array.Fill(output, size, 3, output.Length - 3);
        return output;
    }

    private static double Estimate(DateTime a, DateTime b, DateTime c, DateTime d)
    {
        // A calendar month may span a different number of days in each pair.
        long months = Repeated(Months(a, b), Months(b, c), Months(c, d));
        if (months > 0) return months;

        // Vote on complete spans before converting units. One hour and one day
        // must not be treated as equal simply because both would display as 1.
        long ticks = Repeated((b - a).Ticks, (c - b).Ticks, (d - c).Ticks);
        if (ticks <= 0) return 0;
        if (ticks % TimeSpan.TicksPerDay == 0) return ticks / TimeSpan.TicksPerDay;
        if (ticks % TimeSpan.TicksPerHour == 0) return ticks / TimeSpan.TicksPerHour;
        if (ticks % TimeSpan.TicksPerMinute == 0) return ticks / TimeSpan.TicksPerMinute;
        return ticks / (double)TimeSpan.TicksPerSecond;
    }

    private static long Repeated(long first, long second, long third) =>
        first == second || first == third ? first : second == third ? second : 0;

    private static int Months(DateTime a, DateTime b)
    {
        int n = (b.Year - a.Year) * 12 + b.Month - a.Month;
        if (n <= 0 || a.TimeOfDay != b.TimeOfDay)
            return 0;
        // Test in both directions for a shorter month at either end of the pair.
        return a.AddMonths(n) == b || b.AddMonths(-n) == a ? n : 0;
    }
}
