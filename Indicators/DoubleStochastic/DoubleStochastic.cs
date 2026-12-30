using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Double Stochastic", "Двойной стохастик")]
[HelperName("Double Stochastic", Language = Constants.En)]
[HelperName("Двойной стохастик", Language = Constants.Ru)]
[BlockDescription(nameof(DoubleStochastic))]
[BlockHelperDescription(nameof(DoubleStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(DoubleStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DoubleStochastic : IStreamHandler
{
    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(DoubleStochastic) + "." + nameof(StochPeriod))]
    [BlockHelperDescription(nameof(DoubleStochastic) + "." + nameof(StochPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleStochastic) + "." + nameof(StochPeriod), Constants.En)]
    [HandlerParameter(true, "55", Min = "1", Max = "80", Step = "1", EditorMin = "1", EditorMax = "80", Name = "StochPeriod")]
    public int StochPeriod { get; set; } = 55;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(DoubleStochastic) + "." + nameof(EmaSmoothPeriod))]
    [BlockHelperDescription(nameof(DoubleStochastic) + "." + nameof(EmaSmoothPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DoubleStochastic) + "." + nameof(EmaSmoothPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "5", Max = "25", Step = "5", EditorMin = "5", EditorMax = "25", Name = "EmaSmoothPeriod")]
    public int EmaSmoothPeriod { get; set; } = 15;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Calculate(source.HighPrices, source.LowPrices, source.ClosePrices,
            StochPeriod, EmaSmoothPeriod);
    }

    internal static IList<double> Calculate(IList<double> highs, IList<double> lows,
        IList<double> closes, int stochPeriod, int emaSmoothPeriod)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stochPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(stochPeriod, 80);
        ArgumentOutOfRangeException.ThrowIfLessThan(emaSmoothPeriod, 5);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(emaSmoothPeriod, 25);

        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", "source");

        var result = new double[closes.Count];
        int period = stochPeriod;
        Span<double> windowHighs = stackalloc double[period];
        Span<double> windowLows = stackalloc double[period];
        Span<double> changes = stackalloc double[period];
        double weight = 2.0 / (emaSmoothPeriod + 1);
        double previousK = 0, change = 0, value = 50;
        int length = 0, slot = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double high = highs[i], low = lows[i], close = closes[i];
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close)
                || close < low || close > high)
            {
                result[i] = double.NaN;
                length = slot = 0;
                continue;
            }

            // First stochastic: position of the close in the available price window.
            // Reuse a small circular buffer instead of allocating price and EMA series.
            windowHighs[slot] = high;
            windowLows[slot] = low;
            length = Math.Min(length + 1, period);
            // All prices here are finite, so native min/max instructions are sufficient.
            for (int j = 0; j < length; j++)
            {
                high = double.MaxNative(high, windowHighs[j]);
                low = double.MinNative(low, windowLows[j]);
            }
            double k = Position(close, low, high);
            if (length == 1)
            {
                // Seed the first EMA with K. Its own range is still flat.
                change = 0;
                value = 50;
            }
            else
            {
                // A = EMA(K). Track A[t] - A[t-1] directly: subtracting two
                // rounded EMA levels can erase a real move in a narrow range.
                change = ((emaSmoothPeriod - 1) * change + 2 * (k - previousK))
                    / (emaSmoothPeriod + 1);
                changes[slot] = change;
                // The partial sums are A[t] - A[j] for each j in the second
                // window. Its highest sum is the distance above the lowest A.
                double sum = 0, min = 0, max = 0;
                int index = slot;
                for (int j = 1; j < length; j++)
                {
                    sum += changes[index];
                    min = double.MinNative(min, sum);
                    max = double.MaxNative(max, sum);
                    if (--index < 0) index = period - 1;
                }
                double secondK = max == min ? 50 : 100 * (max / (max - min));
                value += weight * (secondK - value);
            }
            result[i] = value;
            previousK = k;
            if (++slot == period) slot = 0;
        }
        return result;
    }

    private static double Position(double close, double low, double high)
    {
        if (high == low) return 0.5;
        if (double.IsInfinity(high - low))
            return (0.5 * close - 0.5 * low) / (0.5 * high - 0.5 * low);
        return (close - low) / (high - low);
    }
}
