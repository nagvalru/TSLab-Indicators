using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Trend Value", "Граница тренда Trend Value")]
[HelperName("Trend Value", Language = Constants.En)]
[HelperName("Граница тренда Trend Value", Language = Constants.Ru)]
[BlockDescription(nameof(TrendValue))]
[BlockHelperDescription(nameof(TrendValue), Constants.Ru)]
[BlockHelperDescription(nameof(TrendValue), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrendValue : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(TrendValue) + "." + nameof(atrPeriod))]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(atrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(atrPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "atrPeriod", NotOptimized = false)]
    public int atrPeriod { get; set; } = 10;

    [HelperName("Sensitivity", Constants.En)]
    [HelperName("Чувствительность", Constants.Ru)]
    [BlockDescription(nameof(TrendValue) + "." + nameof(atrSensitivity))]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(atrSensitivity), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(atrSensitivity), Constants.En)]
    [HandlerParameter(true, "1.5", Min = "0.1", Max = "3", Step = "0.1", EditorMin = "0.1", EditorMax = "3", Name = "atrSensitivity", NotOptimized = false)]
    public double atrSensitivity { get; set; } = 1.5;

    [HelperName("Average period", Constants.En)]
    [HelperName("Период средних", Constants.Ru)]
    [BlockDescription(nameof(TrendValue) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "13", Min = "5", Max = "40", Step = "1", EditorMin = "5", EditorMax = "40", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 13;

    [HelperName("Offset, %", Constants.En)]
    [HelperName("Смещение, %", Constants.Ru)]
    [BlockDescription(nameof(TrendValue) + "." + nameof(shiftPercent))]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(shiftPercent), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendValue) + "." + nameof(shiftPercent), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "5", Step = "0.1", EditorMin = "0", EditorMax = "5", Name = "shiftPercent", NotOptimized = false)]
    public double shiftPercent { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        var close = source?.ClosePrices;
        if (close is null || close.Count == 0) return Array.Empty<double>();
        var high = source!.HighPrices;
        var low = source.LowPrices;
        int n = Math.Clamp(Period, 5, 40);
        int a = Math.Clamp(atrPeriod, 1, 30);
        decimal k = Setting(atrSensitivity, 0.1, 3, 1.5m);
        decimal shift = Setting(shiftPercent, 0, 5, 0) / 100;
        var result = new double[close.Count];

        // Keep decimal price levels through the strict crossover tests. A small
        // rounding error at a tie could otherwise change the entire next leg.
        Span<decimal> highs = stackalloc decimal[n], lows = stackalloc decimal[n];
        decimal sumH = 0, sumL = 0, weightedH = 0, weightedL = 0;
        decimal upper = 0, lower = 0, prev = 0, atr = 0, seed = 0;
        bool rising = true;
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double hi = high[i], lo = low[i], last = close[i];
            if (!IsPrice(hi) || !IsPrice(lo) || !IsPrice(last))
            {
                result[i] = double.NaN;
                sumH = sumL = weightedH = weightedL = seed = 0;
                count = 0;
                continue;
            }

            decimal h = (decimal)hi, l = (decimal)lo, c = (decimal)last;
            decimal tr = count == 0 ? h - l : Math.Max(h, prev) - Math.Min(l, prev);
            if (count < a)
            {
                seed += tr;
                atr = seed / (count + 1);
            }
            else atr = ((a - 1) * atr + tr) / a;
            prev = c;

            // Subtracting the old sum removes one unit of weight from
            // every bar. The oldest bar then has zero weight.
            int slot = count % n, size = Math.Min(count + 1, n);
            if (count >= n)
            {
                weightedH -= sumH;
                weightedL -= sumL;
                sumH -= highs[slot];
                sumL -= lows[slot];
            }
            sumH += highs[slot] = h;
            sumL += lows[slot] = l;
            weightedH += h * size;
            weightedL += l * size;

            int weights = size * (size + 1) / 2;
            decimal distance = atr * k * k;
            decimal nextUpper = weightedH * (1 + shift) / weights + distance;
            decimal nextLower = weightedL * (1 - shift) / weights - distance;
            if (count == 0) rising = true;
            else
            {
                if (c > upper) rising = true;
                if (c < lower) rising = false;
                // Trail just the selected band, even on a change of side.
                if (rising) nextLower = Math.Max(nextLower, lower);
                else nextUpper = Math.Min(nextUpper, upper);
            }
            upper = nextUpper;
            lower = nextLower;
            result[i] = (double)(rising ? lower : upper);
            ++count;
        }
        return result;
    }

    private static decimal Setting(double x, double min, double max, decimal fallback)
    {
        if (!double.IsFinite(x)) return fallback;
        x = Math.Clamp(x, min, max);
        double step = Math.Round(x, 1);
        return (decimal)(Math.Abs(x - step) < 1e-12 ? step : x);
    }

    // Leave room for the largest triangular weight sum and ATR offset.
    private static bool IsPrice(double x) => Math.Abs(x) <= 1e25;
}
