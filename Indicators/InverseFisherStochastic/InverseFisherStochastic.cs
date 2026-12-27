using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Inverse Fisher Stochastic", "Стохастик с обратным преобразованием Фишера")]
[HelperName("Inverse Fisher Stochastic", Language = Constants.En)]
[HelperName("Стохастик с обратным преобразованием Фишера", Language = Constants.Ru)]
[BlockDescription(nameof(InverseFisherStochastic))]
[BlockHelperDescription(nameof(InverseFisherStochastic), Constants.Ru)]
[BlockHelperDescription(nameof(InverseFisherStochastic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class InverseFisherStochastic : IStreamHandler
{
    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(InverseFisherStochastic) + "." + nameof(NBars))]
    [BlockHelperDescription(nameof(InverseFisherStochastic) + "." + nameof(NBars), Constants.Ru)]
    [BlockHelperDescription(nameof(InverseFisherStochastic) + "." + nameof(NBars), Constants.En)]
    [HandlerParameter(true, "50", Min = "1", Max = "100", Step = "1")]
    public int NBars { get; set; } = 50;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(InverseFisherStochastic) + "." + nameof(MAperiod))]
    [BlockHelperDescription(nameof(InverseFisherStochastic) + "." + nameof(MAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(InverseFisherStochastic) + "." + nameof(MAperiod), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "50", Step = "1")]
    public int MAperiod { get; set; } = 9;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(NBars, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(MAperiod, 1);
        var bars = source.Bars;
        int count = bars.Count;
        var output = new double[count];
        if (count < MAperiod) return output;

        // Both deques hold only candidates for the current high or low.
        // Each bar enters and leaves at most once. No security cache is required.
        int capacity = Math.Min(NBars, count);
        var highs = new Extremes(capacity, true);
        var lows = new Extremes(capacity, false);
        var window = new double[MAperiod];
        int invalidRange = -1;
        double divisor = MAperiod * (MAperiod + 1.0) / 2;
        for (int i = 0; i < count; i++)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            if (!double.IsFinite(high) || !double.IsFinite(low) || high < low)
                invalidRange = i;

            double top = highs.Push(i, double.IsFinite(high) ? high : double.NegativeInfinity);
            double bottom = lows.Push(i, double.IsFinite(low) ? low : double.PositiveInfinity);
            double value = double.NaN;
            if ((invalidRange < 0 || i - invalidRange >= NBars) && double.IsFinite(close))
            {
                // StochK assigns zero to a flat range. Keep exact touches at 0 and 100.
                double k = top == bottom ? 0 : close == top ? 100 : 100 * ((close - bottom) / (top - bottom));
                if (k < 0) k = 0.1;
                if (k > 100) k = 99.9;
                value = (k - 50) * 0.1;
            }

            window[i % MAperiod] = value;
            // Match LWMA up to the first complete window, including index MAperiod - 1.
            if (i + 1 < MAperiod) continue;

            // Recompute the short weighted sum to avoid drift and recover after gaps.
            double weighted = 0;
            int pos = (i + 1) % MAperiod;
            for (int weight = 1; weight <= MAperiod; weight++)
            {
                weighted += weight * window[pos];
                if (++pos == MAperiod) pos = 0;
            }
            output[i] = Math.Tanh(weighted / divisor);
        }
        return output;
    }

    private sealed class Extremes(int capacity, bool maximum)
    {
        private readonly (int Index, double Price)[] _items = new (int, double)[capacity];
        private int _head, _size;

        public double Push(int index, double price)
        {
            if (_size > 0 && _items[_head].Index <= index - capacity)
            {
                _head = (_head + 1) % capacity;
                _size--;
            }
            while (_size > 0)
            {
                double last = _items[(_head + _size - 1) % capacity].Price;
                if (maximum ? last > price : last < price) break;
                _size--;
            }
            _items[(_head + _size) % capacity] = (index, price);
            _size++;
            return _items[_head].Price;
        }
    }
}
