using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Gann HiLo Activator (SSL)", "Активатор Ганна (SSL)")]
[HelperName("Gann HiLo Activator (SSL)", Language = Constants.En)]
[HelperName("Активатор Ганна (SSL)", Language = Constants.Ru)]
[BlockDescription(nameof(SSL))]
[BlockHelperDescription(nameof(SSL), Constants.Ru)]
[BlockHelperDescription(nameof(SSL), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SSL : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(SSL) + "." + nameof(Lb))]
    [BlockHelperDescription(nameof(SSL) + "." + nameof(Lb), Constants.Ru)]
    [BlockHelperDescription(nameof(SSL) + "." + nameof(Lb), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "100", Step = "1", EditorMin = "1", EditorMax = "100", Name = "Lb", NotOptimized = false)]
    public int Lb { get; set; } = 10;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Lb, 1, 100);
        var bars = source.Bars;
        var result = new double[bars.Count];
        Span<double> highs = stackalloc double[period];
        Span<double> lows = stackalloc double[period];
        var highSum = new RollingSum();
        var lowSum = new RollingSum();
        int count = 0, pos = 0;
        bool useLow = true;

        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            if (bar == null || !double.IsFinite(bar.Close) ||
                !double.IsFinite(bar.High) || !double.IsFinite(bar.Low))
            {
                result[i] = double.NaN;
                count = pos = 0;
                highSum = lowSum = default;
                useLow = true;
                continue;
            }

            // Test and plot from the same window, ending at i - 1.
            // Inside the channel keep the side, not yesterday's price.
            if (count == 0)
                result[i] = double.NaN;
            else
            {
                double upper = highSum.Mean(count);
                double lower = lowSum.Mean(count);
                if (useLow)
                {
                    if (Compare(bar.Close, ref lower, lows[..count]) < 0) useLow = false;
                }
                else if (Compare(bar.Close, ref upper, highs[..count]) > 0) useLow = true;
                result[i] = useLow ? lower : upper;
            }

            if (count == period)
            {
                highSum.Add(-highs[pos]);
                lowSum.Add(-lows[pos]);
            }
            else count++;
            highSum.Add(highs[pos] = bar.High);
            lowSum.Add(lows[pos] = bar.Low);
            if (++pos == period) pos = 0;
        }
        return result;
    }

    // A one-bit error on a tie can change the selected side for many bars.
    // Recheck only close calls using decimal price representations. The
    // tolerance selects the arithmetic, it does not turn a breakout into a tie.
    private static int Compare(double close, ref double mean, ReadOnlySpan<double> prices)
    {
        if (prices.Length == 1) return close.CompareTo(mean = prices[0]);
        if (Math.Abs(close - mean) > Math.Max(Math.Abs(close), Math.Abs(mean)) * 1e-14)
            return close.CompareTo(mean);
        if (!TryPrice(close, out decimal price)) return close.CompareTo(mean);
        decimal sum = 0;
        foreach (double value in prices)
        {
            if (!TryPrice(value, out decimal v)) return close.CompareTo(mean);
            sum += v;
        }
        int order = (price * prices.Length).CompareTo(sum);
        if (order == 0) mean = close;
        return order;
    }

    private static bool TryPrice(double value, out decimal price)
    {
        price = 0;
        if (Math.Abs(value) > 1e26) return false;
        price = (decimal)value;
        if ((double)price == value) return true;
        Span<char> text = stackalloc char[32];
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return value.TryFormat(text, out int length, "R", culture)
            && decimal.TryParse(text[..length], System.Globalization.NumberStyles.Float, culture, out price)
            && (double)price == value;
    }

    private struct RollingSum
    {
        private double sum, compensation;

        public void Add(double value)
        {
            // Reserve room for 100 terms, including values near double.MaxValue.
            double term = value / 128;
            double next = sum + term;
            compensation += Math.Abs(sum) >= Math.Abs(term)
                ? (sum - next) + term : (term - next) + sum;
            sum = next;
        }

        public readonly double Mean(int count) => (sum + compensation) / count * 128;
    }
}
