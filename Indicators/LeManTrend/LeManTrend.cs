using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Three Ranges (LeManTrend)", "Три диапазона (LeManTrend)")]
[HelperName("Three Ranges (LeManTrend)", Language = Constants.En)]
[HelperName("Три диапазона (LeManTrend)", Language = Constants.Ru)]
[BlockDescription(nameof(LeManTrend))]
[BlockHelperDescription(nameof(LeManTrend), Constants.Ru)]
[BlockHelperDescription(nameof(LeManTrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LeManTrend : IStreamHandler
{
    [HelperName("Short period", Constants.En)]
    [HelperName("Короткий период", Constants.Ru)]
    [BlockDescription(nameof(LeManTrend) + "." + nameof(MinPeriod))]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MinPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MinPeriod), Constants.En)]
    [HandlerParameter(true, "13", Min = "5", Max = "50", Step = "1", EditorMin = "5", EditorMax = "50", Name = "MinPeriod", NotOptimized = false)]
    public int MinPeriod { get; set; } = 13;

    [HelperName("Medium period", Constants.En)]
    [HelperName("Средний период", Constants.Ru)]
    [BlockDescription(nameof(LeManTrend) + "." + nameof(MiddlePeriod))]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MiddlePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MiddlePeriod), Constants.En)]
    [HandlerParameter(true, "21", Min = "5", Max = "50", Step = "1", EditorMin = "5", EditorMax = "50", Name = "MiddlePeriod", NotOptimized = false)]
    public int MiddlePeriod { get; set; } = 21;

    [HelperName("Long period", Constants.En)]
    [HelperName("Длинный период", Constants.Ru)]
    [BlockDescription(nameof(LeManTrend) + "." + nameof(MaxPeriod))]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MaxPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(MaxPeriod), Constants.En)]
    [HandlerParameter(true, "34", Min = "5", Max = "50", Step = "1", EditorMin = "5", EditorMax = "50", Name = "MaxPeriod", NotOptimized = false)]
    public int MaxPeriod { get; set; } = 34;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(LeManTrend) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "10", Step = "1", EditorMin = "3", EditorMax = "10", Name = "Smooth", NotOptimized = false)]
    public int Smooth { get; set; } = 3;

    [HelperName("Use lows", Constants.En)]
    [HelperName("По минимумам", Constants.Ru)]
    [BlockDescription(nameof(LeManTrend) + "." + nameof(Down))]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(Down), Constants.Ru)]
    [BlockHelperDescription(nameof(LeManTrend) + "." + nameof(Down), Constants.En)]
    [HandlerParameter(true, "false", Name = "Down", NotOptimized = true)]
    public bool Down { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        bool lows = Down;
        var prices = lows ? source.LowPrices : source.HighPrices;
        var result = new double[count];

        // Each window contributes once, even when two periods are equal.
        Accumulate(prices, result, MinPeriod, lows);
        Accumulate(prices, result, MiddlePeriod, lows);
        Accumulate(prices, result, MaxPeriod, lows);
        SmoothInPlace(result, Math.Clamp(Smooth, 3, 10));
        return result;
    }

    private static void Accumulate(IList<double> prices, double[] sums, int period, bool lows)
    {
        int n = Math.Clamp(period, 5, 50);
        Span<int> queue = stackalloc int[n];
        int head = 0, size = 0;

        for (int i = 0; i < sums.Length; ++i)
        {
            double x = prices[i];
            if (!double.IsFinite(x))
            {
                head = size = 0;
                sums[i] = double.NaN;
                continue;
            }

            // The front is the extreme of the available bars including this one.
            if (size > 0 && queue[head] <= i - n)
            {
                head = (head + 1) % n;
                --size;
            }
            while (size > 0)
            {
                double last = prices[queue[(head + size - 1) % n]];
                if (lows ? last < x : last > x) break;
                --size;
            }
            queue[(head + size) % n] = i;
            ++size;
            double extreme = prices[queue[head]];
            sums[i] += lows ? extreme - x : x - extreme;
        }
    }

    // JsMA with the LeManTrend period range, including 3 and 4.
    private static void SmoothInPlace(double[] values, int period)
    {
        double span = 0.45 * (period - 1);
        double b = span / (span + 2.0), a = 1.0 - b;
        double mean = 0, correction = 0, speed = 0, line = 0;
        for (int i = 0; i < values.Length; ++i)
        {
            double sum = values[i];
            if (!double.IsFinite(sum))
            {
                // All three distances start at zero on the next valid bar.
                mean = correction = speed = line = 0;
                continue;
            }
            mean += a * (sum - mean);
            correction = a * (sum - mean) + b * correction;
            // Smooth the DEMA twice. The correction can briefly take it above zero.
            speed = a * a * (mean + correction - line) + b * b * speed;
            line += speed;
            values[i] = line;
        }
    }
}
