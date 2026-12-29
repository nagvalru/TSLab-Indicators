using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Inverse Fisher Williams %R", "Williams %R с обратным преобразованием Фишера")]
[HelperName("Inverse Fisher Williams %R", Language = Constants.En)]
[HelperName("Williams %R с обратным преобразованием Фишера", Language = Constants.Ru)]
[BlockDescription(nameof(VininI_WPR_FO))]
[BlockHelperDescription(nameof(VininI_WPR_FO), Constants.Ru)]
[BlockHelperDescription(nameof(VininI_WPR_FO), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VininI_WPR_FO : IStreamHandler
{
    [HelperName("Williams %R period", Constants.En)]
    [HelperName("Период Williams %R", Constants.Ru)]
    [BlockDescription(nameof(VininI_WPR_FO) + "." + nameof(WPR_Period))]
    [BlockHelperDescription(nameof(VininI_WPR_FO) + "." + nameof(WPR_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(VininI_WPR_FO) + "." + nameof(WPR_Period), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "25", Step = "1", EditorMin = "3", EditorMax = "25", Name = "WPR_Period", NotOptimized = false)]
    public int WPR_Period { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(VininI_WPR_FO) + "." + nameof(MA_Period))]
    [BlockHelperDescription(nameof(VininI_WPR_FO) + "." + nameof(MA_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(VininI_WPR_FO) + "." + nameof(MA_Period), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "MA_Period", NotOptimized = false)]
    public int MA_Period { get; set; } = 9;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = WPR_Period;
        ArgumentOutOfRangeException.ThrowIfLessThan(period, 3, nameof(WPR_Period));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(period, 25, nameof(WPR_Period));
        ArgumentOutOfRangeException.ThrowIfLessThan(MA_Period, 3);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(MA_Period, 50);

        var bars = source.Bars;
        var output = new double[bars.Count];
        double weight = 2.0 / (MA_Period + 1);
        double mean = double.NaN;
        int valid = 0;
        var highs = new Extremes(stackalloc Point[period], true);
        var lows = new Extremes(stackalloc Point[period], false);
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            if (!double.IsFinite(high) || !double.IsFinite(low) || high < low)
            {
                valid = 0;
                output[i] = mean = double.NaN;
                continue;
            }

            // After a bad range, the old extrema expire before the next full window.
            double top = highs.Push(i, high);
            double bottom = lows.Push(i, low);
            // A missing close breaks the EMA, but the bar still contributes its high and low.
            if (++valid < period || !double.IsFinite(close) || close < low || close > high)
            {
                output[i] = mean = double.NaN;
                continue;
            }

            double x = Position(top, bottom, close);
            mean = double.IsNaN(mean) ? x : mean + weight * (x - mean);
            output[i] = Math.Tanh(mean);
        }
        return output;
    }

    private static double Position(double high, double low, double close)
    {
        // (%R + 50) / 10. A flat range contains no directional information.
        if (high == low) return 0;
        if (double.IsInfinity(high - low))
        {
            high *= 0.5;
            low *= 0.5;
            close *= 0.5;
        }
        return 5 * (((close - low) - (high - close)) / (high - low));
    }

    private readonly record struct Point(int Index, double Price);

    // Monotone queues keep the current high and low in O(1) amortized time.
    private ref struct Extremes
    {
        private readonly Span<Point> items;
        private readonly bool maximum;

        public Extremes(Span<Point> buffer, bool findMax)
        {
            items = buffer;
            maximum = findMax;
        }

        private int _head, _size;

        public double Push(int index, double price)
        {
            int length = items.Length;
            while (_size > 0 && items[_head].Index <= index - length)
            {
                _head = (_head + 1) % length;
                _size--;
            }
            while (_size > 0)
            {
                double last = items[(_head + _size - 1) % length].Price;
                if (maximum ? last > price : last < price) break;
                _size--;
            }
            items[(_head + _size) % length] = new Point(index, price);
            _size++;
            return items[_head].Price;
        }
    }
}
