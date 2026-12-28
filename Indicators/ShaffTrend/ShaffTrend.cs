using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Schaff Trend Cycle (STC)", "Цикл тренда Шаффа (STC)")]
[HelperName("Schaff Trend Cycle (STC)", Language = Constants.En)]
[HelperName("Цикл тренда Шаффа (STC)", Language = Constants.Ru)]
[BlockDescription(nameof(ShaffTrend))]
[BlockHelperDescription(nameof(ShaffTrend), Constants.Ru)]
[BlockHelperDescription(nameof(ShaffTrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ShaffTrend : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("Fast EMA period", Constants.En)]
    [HelperName("Период быстрой EMA", Constants.Ru)]
    [BlockDescription(nameof(ShaffTrend) + "." + nameof(FastMAPeriod))]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(FastMAPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(FastMAPeriod), Constants.En)]
    [HandlerParameter(true, "23", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "FastMAPeriod", NotOptimized = false)]
    public int FastMAPeriod { get; set; } = 23;

    [HelperName("Slow EMA period", Constants.En)]
    [HelperName("Период медленной EMA", Constants.Ru)]
    [BlockDescription(nameof(ShaffTrend) + "." + nameof(SlowMAPeriod))]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(SlowMAPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(SlowMAPeriod), Constants.En)]
    [HandlerParameter(true, "50", Min = "20", Max = "200", Step = "1", EditorMin = "20", EditorMax = "200", Name = "SlowMAPeriod", NotOptimized = false)]
    public int SlowMAPeriod { get; set; } = 50;

    [HelperName("Spread smoothing", Constants.En)]
    [HelperName("Сглаживание разности", Constants.Ru)]
    [BlockDescription(nameof(ShaffTrend) + "." + nameof(CDPeriod))]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(CDPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(CDPeriod), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "25", Step = "1", EditorMin = "1", EditorMax = "25", Name = "CDPeriod", NotOptimized = false)]
    public int CDPeriod { get; set; } = 1;

    [HelperName("Cycle period", Constants.En)]
    [HelperName("Период цикла", Constants.Ru)]
    [BlockDescription(nameof(ShaffTrend) + "." + nameof(STCPeriod))]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(STCPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ShaffTrend) + "." + nameof(STCPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "STCPeriod", NotOptimized = false)]
    public int STCPeriod { get; set; } = 10;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(STCPeriod, 5, 30);
        int fast = Math.Clamp(FastMAPeriod, 5, 100);
        int slow = Math.Clamp(SlowMAPeriod, 20, 200);
        int smoothing = Math.Clamp(CDPeriod, 1, 25);
        double keepFast = (fast - 1.0) / (fast + 1);
        double keepSlow = (slow - 1.0) / (slow + 1);
        double alpha = 2.0 / (smoothing + 1);
        var result = new double[source.Count];
        Span<double> spreads = stackalloc double[period];
        Span<double> first = stackalloc double[period];
        int index = 0, count = 0;
        double previous = 0, fastGap = 0, slowGap = 0, spread = 0;
        double k1 = 0, k2 = 0, smooth = 0, cycle = 0;

        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                index = count = 0;
                fastGap = slowGap = spread = k1 = k2 = smooth = cycle = 0;
                continue;
            }

            // STC is scale invariant. A power of two leaves room for
            // differences even when adjacent prices approach opposite limits.
            price *= 0.125;
            double change = count == 0 ? 0 : price - previous;
            previous = price;

            // Keep price - EMA instead of subtracting two nearly equal
            // price levels. Every change contributes from the second bar on.
            fastGap = keepFast * (fastGap + change);
            slowGap = keepSlow * (slowGap + change);
            double macd = slowGap - fastGap;
            spread = smoothing == 1 ? macd : spread + alpha * (macd - spread);

            if (count < period) count++;
            spreads[index] = spread;
            k1 = Position(spreads[..count], spread, k1);
            smooth += 0.5 * (k1 - smooth);
            first[index] = smooth;
            k2 = Position(first[..count], smooth, k2);
            cycle += 0.5 * (k2 - cycle);
            result[i] = cycle;
            if (++index == period) index = 0;
        }
        return result;
    }

    private static double Position(ReadOnlySpan<double> window, double current, double previous)
    {
        double low = current, high = current;
        foreach (double value in window)
        {
            if (value < low) low = value;
            if (value > high) high = value;
        }
        // Carry the raw percentage, then apply smoothing as usual.
        return high > low ? 100 * ((current - low) / (high - low)) : previous;
    }
}
