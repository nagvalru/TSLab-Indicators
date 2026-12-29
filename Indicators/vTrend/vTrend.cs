using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Price Range Midpoint", "Середина ценового диапазона")]
[HelperName("Price Range Midpoint", Language = Constants.En)]
[HelperName("Середина ценового диапазона", Language = Constants.Ru)]
[BlockDescription(nameof(vTrend))]
[BlockHelperDescription(nameof(vTrend), Constants.Ru)]
[BlockHelperDescription(nameof(vTrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class vTrend : IStreamHandler
{
    [HelperName("Length", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(vTrend) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(vTrend) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(vTrend) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "10", Min = "3", Max = "30", Step = "1", EditorMin = "3", EditorMax = "30", NotOptimized = false, Name = "Length")]
    public int Length { get; set; } = 10;

    [HelperName("Histogram", Constants.En)]
    [HelperName("Гистограмма", Constants.Ru)]
    [BlockDescription(nameof(vTrend) + "." + nameof(Histogram))]
    [BlockHelperDescription(nameof(vTrend) + "." + nameof(Histogram), Constants.Ru)]
    [BlockHelperDescription(nameof(vTrend) + "." + nameof(Histogram), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Histogram")]
    public bool Histogram { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Length;
        if (n is < 3 or > 30) throw new ArgumentOutOfRangeException(nameof(Length));
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        bool histogram = Histogram;
        // The queues hold candidate extremes in time order. Each quote
        // enters and leaves each queue at most once, including on ties.
        var highs = new MaxQueue(stackalloc (int, double)[n]);
        var lows = new MaxQueue(stackalloc (int, double)[n]);
        int gap = -n, direction = 0;
        double previous = double.NaN, prevHigh = double.NaN, prevLow = double.NaN;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double h = bar.High, l = bar.Low;
            if (!double.IsFinite(h) || !double.IsFinite(l) || h < l)
            {
                gap = i;
                direction = 0;
                previous = prevHigh = prevLow = double.NaN;
                highs.Clear();
                lows.Clear();
                output[i] = double.NaN;
                continue;
            }

            double high = highs.Push(i, h), low = -lows.Push(i, -l);
            // Start with the available bars. After a missing quote wait
            // until the entire range is known again.
            if (i - gap < n)
            {
                output[i] = double.NaN;
                continue;
            }

            if (high != prevHigh || low != prevLow)
            {
                double midpoint = Midpoint(high, low);
                if (midpoint > previous) direction = 1;
                if (midpoint < previous) direction = -1;
                previous = midpoint;
                prevHigh = high;
                prevLow = low;
            }
            output[i] = histogram ? direction : previous;
        }
        return output;
    }

    private static double Midpoint(double high, double low)
    {
        // Equal decimal sums such as 0.1 + 0.2 and 0 + 0.3 must give
        // the same price and must not reverse the last direction.
        if (Math.Abs(high) <= 1e28 && Math.Abs(low) <= 1e28
            && (high == 0 || Math.Abs(high) >= 1e-12) && (low == 0 || Math.Abs(low) >= 1e-12))
        {
            decimal h = (decimal)high, l = (decimal)low;
            if ((double)h == high && (double)l == low)
                return (double)((h + l) / 2m);
        }
        // Keep the input precision if a quote cannot round-trip in decimal.
        double sum = high + low;
        return double.IsFinite(sum) ? sum * 0.5 : high * 0.5 + low * 0.5;
    }

    private ref struct MaxQueue(Span<(int Index, double Price)> items)
    {
        private readonly Span<(int Index, double Price)> _items = items;
        private int _head, _size;

        public void Clear() => _head = _size = 0;

        public double Push(int index, double price)
        {
            if (_size > 0 && _items[_head].Index <= index - _items.Length)
            {
                if (++_head == _items.Length) _head = 0;
                --_size;
            }
            int next = _head + _size;
            if (next >= _items.Length) next -= _items.Length;
            while (_size > 0)
            {
                int last = next == 0 ? _items.Length - 1 : next - 1;
                if (_items[last].Price > price) break;
                next = last;
                --_size;
            }
            _items[next] = (index, price);
            ++_size;
            return _items[_head].Price;
        }
    }
}
