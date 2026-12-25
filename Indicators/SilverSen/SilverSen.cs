using TSLab.Script;
using TSLab.Script.Helpers;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Price Range Level", "Уровень в ценовом диапазоне")]
[HelperName("Price Range Level", Language = Constants.En)]
[HelperName("Уровень в ценовом диапазоне", Language = Constants.Ru)]
[BlockDescription(nameof(SilverSen))]
[BlockHelperDescription(nameof(SilverSen), Constants.Ru)]
[BlockHelperDescription(nameof(SilverSen), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SilverSen : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(SilverSen) + "." + nameof(SSPeriod))]
    [BlockHelperDescription(nameof(SilverSen) + "." + nameof(SSPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SilverSen) + "." + nameof(SSPeriod), Constants.En)]
    [HandlerParameter(true, "26", Min = "2", Max = "20", Step = "2", EditorMin = "1")]
    public int SSPeriod { get; set; } = 26;

    [HelperName("Level, %", Constants.En)]
    [HelperName("Уровень, %", Constants.Ru)]
    [BlockDescription(nameof(SilverSen) + "." + nameof(SSK))]
    [BlockHelperDescription(nameof(SilverSen) + "." + nameof(SSK), Constants.Ru)]
    [BlockHelperDescription(nameof(SilverSen) + "." + nameof(SSK), Constants.En)]
    [HandlerParameter(true, "73.4", Min = "50", Max = "100", Step = "1", NumberDecimalDigits = 1)]
    public double SSK { get; set; } = 73.4;

    public IList<double> Execute(ISecurity source)
    {
        if (source == null)
            return Array.Empty<double>();
        int period = SSPeriod;
        if (period < 1)
            throw new ArgumentOutOfRangeException(nameof(SSPeriod));

        var highs = source.HighPrices;
        var result = new double[highs.Count];
        if (result.Length <= period)
            return result;

        var lows = source.LowPrices;
        double percent = SSK;
        // Two monotonic queues. Each price enters and leaves at most once.
        var pool = System.Buffers.ArrayPool<(int Index, double Price)>.Shared;
        (int Index, double Price)[]? buffer = null;
        Span<(int Index, double Price)> space = period <= 128
            ? stackalloc (int, double)[2 * period]
            : (buffer = pool.Rent(checked(2 * period)));
        try
        {
            var upper = new RollingMaximum(space[..period]);
            var invertedLow = new RollingMaximum(space.Slice(period, period));
            // The first level is at index period, using bars 1..period.
            for (int i = 1; i < result.Length; i++)
            {
                double high = upper.Push(i, highs[i]);
                double low = -invertedLow.Push(i, -lows[i]);
                if (i >= period)
                    result[i] = low + (high - low) * percent * 0.01;
            }
        }
        finally
        {
            if (buffer != null)
                pool.Return(buffer);
        }
        return result;
    }

    private ref struct RollingMaximum(Span<(int Index, double Price)> items)
    {
        private readonly Span<(int Index, double Price)> _items = items;
        private int _head, _count;

        public double Push(int index, double price)
        {
            if (_count != 0 && _items[_head].Index <= index - _items.Length)
            {
                if (++_head == _items.Length)
                    _head = 0;
                _count--;
            }

            // In the original scan a missing current price propagates only
            // on this bar. Comparisons with earlier NaNs never replace a price.
            if (double.IsNaN(price))
                return price;

            int next = _head + _count;
            if (next >= _items.Length)
                next -= _items.Length;
            while (_count != 0)
            {
                int last = next == 0 ? _items.Length - 1 : next - 1;
                if (_items[last].Price > price)
                    break;
                next = last;
                _count--;
            }
            _items[next] = (index, price);
            _count++;
            return _items[_head].Price;
        }
    }
}
