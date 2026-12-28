using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Williams Market Facilitation Index", "Индекс облегчения рынка Вильямса")]
[HelperName("Williams Market Facilitation Index", Language = Constants.En)]
[HelperName("Индекс облегчения рынка Вильямса", Language = Constants.Ru)]
[BlockDescription(nameof(MFI_Williams_max))]
[BlockHelperDescription(nameof(MFI_Williams_max), Constants.Ru)]
[BlockHelperDescription(nameof(MFI_Williams_max), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MFI_Williams_max : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(MFI_Williams_max) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(MFI_Williams_max) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(MFI_Williams_max) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "200", Step = "1", EditorMin = "1", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        var high = source.HighPrices;
        var low = source.LowPrices;
        var volume = source.Volumes;
        var result = new double[count];
        int n = Math.Clamp(Period, 1, count);
        if (n == 1)
        {
            for (int i = 0; i < count; ++i)
            {
                double h = high[i], l = low[i], v = volume[i];
                result[i] = Valid(h, l, v) ? Ratio(h, l, v) : double.NaN;
            }
            return result;
        }

        Span<int> highs = n <= 256 ? stackalloc int[n] : new int[n];
        Span<int> lows = n <= 256 ? stackalloc int[n] : new int[n];
        Span<int> volumes = n <= 256 ? stackalloc int[n] : new int[n];
        var top = new Extreme(highs, high, true);
        var bottom = new Extreme(lows, low, false);
        var peak = new Extreme(volumes, volume, true);
        int lastInvalid = -n;
        for (int i = 0; i < count; ++i)
        {
            if (!Valid(high[i], low[i], volume[i]))
            {
                lastInvalid = i;
                top.Clear();
                bottom.Clear();
                peak.Clear();
                result[i] = double.NaN;
                continue;
            }

            // Rebuild the three extrema while the missing bar is still in the window.
            double h = top.Add(i), l = bottom.Add(i), v = peak.Add(i);
            result[i] = lastInvalid > i - n ? double.NaN : Ratio(h, l, v);
        }
        return result;
    }

    private static bool Valid(double high, double low, double volume) =>
        double.IsFinite(high) && double.IsFinite(low) && high >= low &&
        double.IsFinite(volume) && volume >= 0;

    private static double Ratio(double high, double low, double volume)
    {
        if (volume == 0) return double.NaN;
        double value = (high - low) / volume;
        return double.IsFinite(value) ? value : double.NaN;
    }

    // The front of each monotonic queue holds the current extreme.
    private ref struct Extreme(Span<int> storage, IList<double> prices, bool maximum)
    {
        private readonly Span<int> _indices = storage;
        private int _head, _size;

        public void Clear() => _head = _size = 0;

        public double Add(int index)
        {
            int n = _indices.Length;
            if (_size > 0 && _indices[_head] <= index - n)
            {
                _head = (_head + 1) % n;
                --_size;
            }
            double value = prices[index];
            while (_size > 0)
            {
                double tail = prices[_indices[(_head + _size - 1) % n]];
                if (maximum ? tail > value : tail < value) break;
                --_size;
            }
            _indices[(_head + _size) % n] = index;
            ++_size;
            return prices[_indices[_head]];
        }
    }
}
