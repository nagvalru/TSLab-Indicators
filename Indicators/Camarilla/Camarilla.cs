using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Camarilla Levels", "Уровни Камарилья")]
[HelperName("Camarilla Levels", Language = Constants.En)]
[HelperName("Уровни Камарилья", Language = Constants.Ru)]
[BlockDescription(nameof(Camarilla))]
[BlockHelperDescription(nameof(Camarilla), Constants.Ru)]
[BlockHelperDescription(nameof(Camarilla), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Camarilla : IStreamHandler
{
    [HelperName("Level", Constants.En)]
    [HelperName("Уровень", Constants.Ru)]
    [BlockDescription(nameof(Camarilla) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(Camarilla) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(Camarilla) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "12", Step = "1", EditorMin = "0", EditorMax = "12")]
    public int Output { get; set; }

    [HelperName("G factor", Constants.En)]
    [HelperName("Коэффициент G", Constants.Ru)]
    [BlockDescription(nameof(Camarilla) + "." + nameof(G_coef))]
    [BlockHelperDescription(nameof(Camarilla) + "." + nameof(G_coef), Constants.Ru)]
    [BlockHelperDescription(nameof(Camarilla) + "." + nameof(G_coef), Constants.En)]
    [HandlerParameter(true, "0.2", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1")]
    public double G_coef { get; set; } = 0.2;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int level = Output;
        double g = G_coef;
        if (level is < 0 or > 12) throw new ArgumentOutOfRangeException(nameof(Output));
        if (!double.IsFinite(g) || g is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(G_coef));

        var bars = source.Bars;
        int count = bars.Count;
        if (count == 0) return Array.Empty<double>();

        var result = new double[count];
        var first = bars[0];
        var date = first.Date.Date;
        double high = first.High, low = first.Low, close = first.Close;
        // The first date has no predecessor. Freeze the completed range only
        // when a new date appears, even across a weekend or a longer gap.
        double value = double.NaN;
        result[0] = value;
        for (int i = 1; i < count; ++i)
        {
            var bar = bars[i];
            var nextDate = bar.Date.Date;
            if (nextDate != date)
            {
                value = Calculate(level, g, high, low, close);
                date = nextDate;
                high = bar.High;
                low = bar.Low;
            }
            else
            {
                high = Math.Max(high, bar.High);
                low = Math.Min(low, bar.Low);
            }
            close = bar.Close;
            result[i] = value;
        }
        return result;
    }

    private static double Calculate(int level, double g, double high, double low, double close)
    {
        if (level == 0) return (high + low + close) / 3;

        // Codes 1..5 are the lower levels, 6..10 the upper levels.
        // Keep 1.1 intact until division to avoid rounded multipliers.
        double span = (high - low) * 1.1;
        if (level is <= 4 or (>= 6 and <= 9))
        {
            int divisor = level switch
            {
                1 or 6 => 12,
                2 or 7 => 6,
                3 or 8 => 4,
                _ => 2
            };
            return level <= 4 ? close - span / divisor : close + span / divisor;
        }

        // G1 and G2 interpolate from the fourth level to the fifth.
        // The zero endpoint needs no ratio, even when the daily low is zero.
        double fourth = level == 11 ? close + span / 2 : close - span / 2;
        if (level >= 11 && g == 0) return fourth;
        if (low == 0) return double.NaN;
        double upper = high / low * close;
        double fifth = level is 10 or 11 ? upper : close - (upper - close);
        if (level <= 10 || g == 1) return fifth;
        return fourth + (fifth - fourth) * g;
    }
}
