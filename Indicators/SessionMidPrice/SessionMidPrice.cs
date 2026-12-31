using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Session Range Midpoint", "Середина диапазона сессии")]
[HelperName("Session Range Midpoint", Language = Constants.En)]
[HelperName("Середина диапазона сессии", Language = Constants.Ru)]
[BlockDescription(nameof(SessionMidPrice))]
[BlockHelperDescription(nameof(SessionMidPrice), Constants.Ru)]
[BlockHelperDescription(nameof(SessionMidPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SessionMidPrice : IStreamHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    [HelperName("Sessions back", Constants.En)]
    [HelperName("Сессий назад", Constants.Ru)]
    [BlockDescription(nameof(SessionMidPrice) + "." + nameof(Sessions))]
    [BlockHelperDescription(nameof(SessionMidPrice) + "." + nameof(Sessions), Constants.Ru)]
    [BlockHelperDescription(nameof(SessionMidPrice) + "." + nameof(Sessions), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "10", Step = "1", EditorMin = "0", EditorMax = "10")]
    public int Sessions { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int back = Sessions;
        if (back is < 0 or > 10)
            throw new ArgumentOutOfRangeException(nameof(Sessions));

        var bars = source.Bars;
        var result = new double[bars.Count];
        // Store only the requested number of preceding dates and the current date.
        int size = back + 1;
        Span<double> midpoints = stackalloc double[size];
        int day = -1;
        DateTime previous = default;
        double low = 0, high = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            DateTime date = bar.Date.Date;
            if (i == 0 || date != previous)
            {
                ++day;
                previous = date;
                low = double.PositiveInfinity;
                high = double.NegativeInfinity;
            }

            double barLow = bar.Low, barHigh = bar.High;
            if (!double.IsFinite(barLow) || !double.IsFinite(barHigh) || barLow > barHigh)
            {
                // Incomplete extremes invalidate this range until the next date.
                low = high = double.NaN;
            }
            else
            {
                low = Math.Min(low, barLow);
                high = Math.Max(high, barHigh);
            }

            // Halve first only on overflow to preserve small subnormal values.
            double sum = low + high;
            midpoints[day % size] = double.IsInfinity(sum) ? low / 2 + high / 2 : sum / 2;
            result[i] = day < back ? double.NaN : midpoints[(day - back) % size];
        }
        return result;
    }
}
