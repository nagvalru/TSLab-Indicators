using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Keltner Channel Width", "Ширина канала Кельтнера")]
[HelperName("Keltner Channel Width", Language = Constants.En)]
[HelperName("Ширина канала Кельтнера", Language = Constants.Ru)]
[BlockDescription(nameof(KBWidth))]
[BlockHelperDescription(nameof(KBWidth), Constants.Ru)]
[BlockHelperDescription(nameof(KBWidth), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[HandlerDecimals(2)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KBWidth : IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(KBWidth) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "10", Max = "30", Step = "1")]
    public int AtrPeriod { get; set; } = 10;

    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(KBWidth) + "." + nameof(BandsMultiplier))]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(BandsMultiplier), Constants.Ru)]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(BandsMultiplier), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "3", Step = "1")]
    public double BandsMultiplier { get; set; } = 2;

    [HelperName("Average period", Constants.En)]
    [HelperName("Период средней", Constants.Ru)]
    [BlockDescription(nameof(KBWidth) + "." + nameof(BandsPeriod))]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(BandsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(BandsPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "40", Step = "1")]
    public int BandsPeriod { get; set; } = 20;

    [HelperName("Normalization period", Constants.En)]
    [HelperName("Период нормирования", Constants.Ru)]
    [BlockDescription(nameof(KBWidth) + "." + nameof(NormPeriod))]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(NormPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(NormPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "50", Max = "100", Step = "10", EditorMin = "0", EditorMax = "500")]
    public int NormPeriod { get; set; } = 0;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(KBWidth) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(KBWidth) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1")]
    public int Smooth { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        var bars = source?.Bars;
        if (bars is null || bars.Count == 0) return Array.Empty<double>();
        int period = BandsPeriod, atrPeriod = AtrPeriod, window = NormPeriod, smooth = Smooth;
        double multiplier = BandsMultiplier;
        var width = new double[bars.Count];
        if (period <= 0 || atrPeriod <= 0 || window < 0 || smooth < 0 || !double.IsFinite(multiplier))
        {
            Array.Fill(width, double.NaN);
            return width;
        }

        // Match the channel's EMA of typical price and its ATR from the first bar.
        // Subtract the actual bands: rearranging the formula can change the
        // extremes of a nearly flat window, and hence the normalized value.
        var middle = KeltnerBands.Calculate(source!, atrPeriod, period, 2, multiplier, 0);
        double atr = 0;
        for (int i = 0; i < width.Length; ++i)
        {
            if (i > 0)
            {
                var bar = bars[i];
                atr = KeltnerBands.NextAtr(i, atrPeriod, atr, bar.High, bar.Low, bars[i - 1].Close);
            }
            double m = middle[i], offset = multiplier * atr;
            double value = m == 0 ? double.NaN : 100 * ((m + offset) - (m - offset)) / m;
            width[i] = double.IsFinite(value) ? value : double.NaN;
        }

        if (window > 0) width = Normalize(width, window);
        // The original applies JMA last, with phase zero and no clipping.
        return smooth > 0 ? KeltnerBands.Jurik(width, smooth) : width;
    }

    private static double[] Normalize(double[] width, int period)
    {
        int capacity = Math.Min(width.Length, period);
        var lows = new Extrema(capacity, minimum: true);
        var highs = new Extrema(capacity, minimum: false);
        var output = new double[width.Length];
        int missing = -1;
        for (int i = 0; i < width.Length; ++i)
        {
            if (double.IsNaN(width[i])) missing = i;
            // Keep a gap until it leaves the lookback. Use all available
            // values on the first bars, including the current observation.
            if (missing == i)
            {
                output[i] = double.NaN;
                continue;
            }
            double low = lows.Push(width, i);
            double high = highs.Push(width, i);
            output[i] = missing >= 0 && i - missing < period
                ? double.NaN
                : high == low ? 0 : (width[i] - low) / (high - low);
        }
        return output;
    }

    // A sliding monotone queue. Each index enters and leaves at most once.
    private sealed class Extrema(int capacity, bool minimum)
    {
        private readonly int[] _indices = new int[capacity];
        private int _head, _size;

        public double Push(double[] data, int index)
        {
            while (_size > 0 && _indices[_head] <= index - capacity)
            {
                _head = (_head + 1) % capacity;
                --_size;
            }
            while (_size > 0)
            {
                double tail = data[_indices[(_head + _size - 1) % capacity]];
                if (minimum ? tail < data[index] : tail > data[index]) break;
                --_size;
            }
            _indices[(_head + _size) % capacity] = index;
            ++_size;
            return data[_indices[_head]];
        }
    }
}
