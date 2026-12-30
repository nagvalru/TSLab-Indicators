using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double Smoothed Stochastic", "Стохастик с двойным сглаживанием")]
[HelperName("Double Smoothed Stochastic", Language = Constants.En)]
[HelperName("Стохастик с двойным сглаживанием", Language = Constants.Ru)]
[BlockDescription(nameof(DoubleSmoothedStochastic))]
[BlockHelperDescription(nameof(DoubleSmoothedStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(DoubleSmoothedStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DoubleSmoothedStochastic : IStreamHandler
{
    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Period")]
    public int Period { get; set; } = 5;

    [HelperName("First EMA period", Constants.En)]
    [HelperName("Период первой EMA", Constants.Ru)]
    [BlockDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period2))]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period2), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period2), Constants.En)]
    [HandlerParameter(true, "20", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100", Name = "Period2")]
    public int Period2 { get; set; } = 20;

    [HelperName("Second EMA period", Constants.En)]
    [HelperName("Период второй EMA", Constants.Ru)]
    [BlockDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period1))]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period1), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleSmoothedStochastic) + "." + nameof(Period1), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "100", Step = "5", EditorMin = "5", EditorMax = "100", Name = "Period1")]
    public int Period1 { get; set; } = 10;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(Period, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Period, 20);
        ArgumentOutOfRangeException.ThrowIfLessThan(Period1, 5);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Period1, 100);
        ArgumentOutOfRangeException.ThrowIfLessThan(Period2, 5);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Period2, 100);

        var highs = source.HighPrices;
        var lows = source.LowPrices;
        var closes = source.ClosePrices;
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", nameof(source));

        var result = new double[closes.Count];
        double first = 2.0 / (Period2 + 1), second = 2.0 / (Period1 + 1);
        double distance1 = 0, range1 = 0, distance2 = 0, range2 = 0;
        int start = 0, scale = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                result[i] = double.NaN;
                start = i + 1;
                scale = 0;
                continue;
            }

            // The interval includes this bar and at most 19 earlier bars.
            int left = Math.Max(start, i - Period + 1);
            for (int j = left; j < i; j++)
            {
                high = Math.Max(high, highs[j]);
                low = Math.Min(low, lows[j]);
            }

            double range = high - low, distance = close - low;
            // Keep a common power-of-two scale for both EMA pairs. This also
            // prevents the two decaying sums from rounding to the same subnormal
            // value during a long run of zero ranges.
            if (scale != 0 || !double.IsFinite(range) || range is > 0 and < 1e-200
                || (range == 0 && i > start && range2 is > 0 and < 1e-200))
            {
                int incoming = range == 0 ? int.MinValue :
                    double.IsFinite(range) ? Math.ILogB(range) : 1024;
                int previous = i == start || range2 == 0 ? int.MinValue :
                    Math.ILogB(Math.Max(range1, range2)) + scale;
                int exponent = Math.Max(incoming, previous);
                int next = exponent == int.MinValue ? 0 : exponent;
                if (i != start)
                {
                    distance1 = Math.ScaleB(distance1, scale - next);
                    range1 = Math.ScaleB(range1, scale - next);
                    distance2 = Math.ScaleB(distance2, scale - next);
                    range2 = Math.ScaleB(range2, scale - next);
                }
                scale = next;
                distance = double.IsFinite(distance) ? Math.ScaleB(distance, -scale)
                    : Math.ScaleB(close, -scale) - Math.ScaleB(low, -scale);
                range = double.IsFinite(range) ? Math.ScaleB(range, -scale)
                    : Math.ScaleB(high, -scale) - Math.ScaleB(low, -scale);
            }

            if (i == start)
            {
                distance1 = distance2 = distance;
                range1 = range2 = range;
            }
            else
            {
                distance1 += first * (distance - distance1);
                range1 += first * (range - range1);
                distance2 += second * (distance1 - distance2);
                range2 += second * (range1 - range2);
            }

            result[i] = range2 == 0 ? 50 : 100 * (distance2 / range2);
        }
        return result;
    }
}
