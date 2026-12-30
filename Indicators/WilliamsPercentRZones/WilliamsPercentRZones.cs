using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Williams %R Zones", "Зоны %R Вильямса")]
[HelperName("Williams %R Zones", Language = Constants.En)]
[HelperName("Зоны %R Вильямса", Language = Constants.Ru)]
[BlockDescription(nameof(WilliamsPercentRZones))]
[BlockHelperDescription(nameof(WilliamsPercentRZones), Constants.Ru)]
[BlockHelperDescription(nameof(WilliamsPercentRZones), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WilliamsPercentRZones : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentRZones) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "200", Step = "1", EditorMin = "1", Name = "Period")]
    public int Period { get; set; } = 14;

    [HelperName("Upper zone threshold", Constants.En)]
    [HelperName("Порог верхней зоны", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentRZones) + "." + nameof(n1))]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(n1), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(n1), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "n1")]
    public int n1 { get; set; } = 9;

    [HelperName("Lower zone threshold", Constants.En)]
    [HelperName("Порог нижней зоны", Constants.Ru)]
    [BlockDescription(nameof(WilliamsPercentRZones) + "." + nameof(n2))]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(n2), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsPercentRZones) + "." + nameof(n2), Constants.En)]
    [HandlerParameter(true, "49", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "n2")]
    public int n2 { get; set; } = 49;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, upper = n1, lower = n2;
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(Period));
        if (upper is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(n1));
        if (lower is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(n2));

        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        int n = close.Count;
        if (high.Count != n || low.Count != n)
            throw new ArgumentException("OHLC series lengths must match.", nameof(source));
        if (n == 0) return Array.Empty<double>();

        var result = new double[n];
        int capacity = Math.Min(period, n);
        Span<int> maxima = capacity <= 256 ? stackalloc int[capacity] : new int[capacity];
        Span<int> minima = capacity <= 256 ? stackalloc int[capacity] : new int[capacity];
        int hStart = 0, lStart = 0, hCount = 0, lCount = 0;
        for (int i = 0; i < n; i++)
        {
            double h = high[i], l = low[i], c = close[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || !(c >= l && c <= h))
            {
                result[i] = double.NaN;
                hStart = lStart = hCount = lCount = 0;
                continue;
            }

            double top = Push(high, i, maxima, ref hStart, ref hCount, true);
            double bottom = Push(low, i, minima, ref lStart, ref lCount, false);
            result[i] = Zone(top, bottom, c, upper, lower);
        }
        return result;
    }

    private static int Zone(double high, double low, double close, int upper, int lower)
    {
        if (high == low) return 0; // No position within a range can be inferred.
        if (high == close) return 1;

        // For integer thresholds, ceil(x) > n2 iff x > n2, and
        // ceil(x) < n1 iff x <= n1 - 1. The lower zone takes priority.
        double range = high - low;
        double fraction = (high - close) / range;
        double score = 100 * fraction * fraction;
        // A rounded subtraction can lose the last bit of the close. Near a
        // boundary, compare the squared differences of the exact inputs.
        // This bound only selects the exact path and never widens a zone.
        if (!double.IsFinite(range) || Math.Abs(score - lower) <= 1e-12 ||
            (upper > 1 && Math.Abs(score - (upper - 1)) <= 1e-12))
            return ExactZone(high, low, close, upper, lower);
        if (score > lower) return -1;
        return upper > 1 && score <= upper - 1 ? 1 : 0;
    }

    private static int ExactZone(double high, double low, double close, int upper, int lower)
    {
        int exponent = Math.Min(Power(high), Math.Min(Power(low), Power(close)));
        BigInteger h = Units(high, exponent);
        BigInteger gap = h - Units(close, exponent);
        BigInteger width = h - Units(low, exponent);
        BigInteger left = 100 * gap * gap;
        BigInteger right = width * width;
        if (left > lower * right) return -1;
        return left <= (upper - 1) * right ? 1 : 0;
    }

    // Express all three finite binary64 values as integers in a common unit.
    private static int Power(double x) => x == 0 ? int.MaxValue : Math.Max(Math.ILogB(x) - 52, -1074);

    private static BigInteger Units(double x, int exponent)
    {
        if (x == 0) return BigInteger.Zero;
        int power = Power(x);
        return new BigInteger(Math.ScaleB(x, -power)) << (power - exponent);
    }

    // Each index enters and leaves a monotone queue at most once.
    // Until the window fills, the front is the extreme since the last gap.
    private static double Push(IList<double> prices, int index, Span<int> queue,
        ref int first, ref int count, bool maximum)
    {
        int n = queue.Length;
        if (count > 0 && queue[first] <= index - n)
        {
            first = (first + 1) % n;
            count--;
        }
        double value = prices[index];
        while (count > 0)
        {
            double tail = prices[queue[(first + count - 1) % n]];
            if (maximum ? tail > value : tail < value) break;
            count--;
        }
        queue[(first + count) % n] = index;
        count++;
        return prices[queue[first]];
    }
}
