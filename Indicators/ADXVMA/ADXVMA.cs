using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ADX Variable Moving Average", "Адаптивная средняя ADXVMA")]
[HelperName("ADX Variable Moving Average", Language = Constants.En)]
[HelperName("Адаптивная средняя ADXVMA", Language = Constants.Ru)]
[BlockDescription(nameof(ADXVMA))]
[BlockHelperDescription(nameof(ADXVMA), Constants.Ru)]
[BlockHelperDescription(nameof(ADXVMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ADXVMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    private int _period = 10;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(ADXVMA) + "." + nameof(AdxVmaPeriod))]
    [BlockHelperDescription(nameof(ADXVMA) + "." + nameof(AdxVmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(ADXVMA) + "." + nameof(AdxVmaPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "5", Max = "30", Step = "1", Name = "AdxVmaPeriod", NotOptimized = false)]
    public int AdxVmaPeriod
    {
        get => _period;
        set => _period = Math.Max(1, value);
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = AdxVmaPeriod;
        var result = new double[source.Count];
        if (result.Length <= n) return result;

        // The first n inputs are skipped entirely. Even the first change is
        // measured from zero. Keep the final zero as the initial range endpoint.
        double last = 0, up = 0, down = 0, positive = 0, negative = 0, strength = 0;
        int span = Math.Max(2, n);
        var highs = new Peak(span);
        var lows = new Peak(span);
        highs.Push(n - 1, 0);
        lows.Push(n - 1, 0);

        double Smooth(double previous, double value) => ((n - 1.0) * previous + value) / n;

        for (int i = n; i < result.Length; i++)
        {
            double current = source[i];
            double change = current - last;
            last = current;
            up = Smooth(up, change > 0 ? change : 0);
            down = Smooth(down, change > 0 ? 0 : -change);

            double movement = up + down;
            positive = Smooth(positive, movement > 0 ? up / movement : 0);
            negative = Smooth(negative, movement > 0 ? down / movement : 0);
            double sum = positive + negative;
            strength = Smooth(strength, sum > 0 ? Math.Abs(positive - negative) / sum : 0);

            // The relative position within the recent range determines the
            // weight of the input. Preserve rounding even on a flat segment.
            double high = highs.Push(i, strength);
            double low = -lows.Push(i, -strength);
            double fraction = high > low ? (strength - low) / (high - low) : 0;
            result[i] = ((n - fraction) * result[i - 1] + fraction * current) / n;
        }
        return result;
    }

    // Decreasing deque. A newer equal or higher value outlives the older one.
    // Negating the input lets the same logic find the minimum.
    private sealed class Peak(int span)
    {
        private readonly (int Index, double Value)[] _items = new (int, double)[span];
        private int _head, _count;

        public double Push(int index, double value)
        {
            if (_count != 0 && _items[_head].Index <= index - span)
            {
                if (++_head == span) _head = 0;
                _count--;
            }
            while (_count != 0)
            {
                int tail = _head + _count - 1;
                if (tail >= span) tail -= span;
                if (_items[tail].Value > value) break;
                _count--;
            }
            int next = _head + _count;
            if (next >= span) next -= span;
            _items[next] = (index, value);
            _count++;
            return _items[_head].Value;
        }
    }
}
