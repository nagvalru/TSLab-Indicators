using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Adaptive Moving Average (NRMA)", "Адаптивная средняя (NRMA)")]
[HelperName("Adaptive Moving Average (NRMA)", Language = Constants.En)]
[HelperName("Адаптивная средняя (NRMA)", Language = Constants.Ru)]
[BlockDescription(nameof(NRMA))]
[BlockHelperDescription(nameof(NRMA), Constants.Ru)]
[BlockHelperDescription(nameof(NRMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NRMA : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Offset, %", Constants.En)]
    [HelperName("Отступ, %", Constants.Ru)]
    [BlockDescription(nameof(NRMA) + "." + nameof(K))]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(K), Constants.Ru)]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(K), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "10", Step = "0.1", Name = "K", NotOptimized = false)]
    public double K { get; set; } = 0.5;

    [HelperName("Minimum period", Constants.En)]
    [HelperName("Минимальный период", Constants.Ru)]
    [BlockDescription(nameof(NRMA) + "." + nameof(MaMinPeriod))]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(MaMinPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(MaMinPeriod), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "20", Step = "1", Name = "MaMinPeriod", NotOptimized = false)]
    public int MaMinPeriod { get; set; } = 2;

    [HelperName("Exponent", Constants.En)]
    [HelperName("Степень", Constants.Ru)]
    [BlockDescription(nameof(NRMA) + "." + nameof(Sharp))]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(Sharp), Constants.Ru)]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(Sharp), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "3", Step = "1", Name = "Sharp", NotOptimized = false)]
    public int Sharp { get; set; } = 2;

    [HelperName("Show reversal level (NRTR)", Constants.En)]
    [HelperName("Показать уровень разворота (NRTR)", Constants.Ru)]
    [BlockDescription(nameof(NRMA) + "." + nameof(ShowNRTR))]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(ShowNRTR), Constants.Ru)]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(ShowNRTR), Constants.En)]
    [HandlerParameter(true, "false", Name = "ShowNRTR", NotOptimized = true)]
    public bool ShowNRTR { get; set; } = false;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(NRMA) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(NRMA) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "3", Min = "2", Max = "10", Step = "1", Name = "Smooth", NotOptimized = false)]
    public int Smooth { get; set; } = 3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var output = new double[bars.Count];
        if (output.Length == 0) return output;

        double offset = (double.IsFinite(K) ? Math.Clamp(K, 0.1, 10.0) : 0.5) / 100;
        decimal gap = (decimal)offset;
        double fast = 2.0 / (Math.Clamp(MaMinPeriod, 2, 20) + 1);
        int power = Math.Clamp(Sharp, 2, 3);
        int length = Math.Clamp(Smooth, 2, 10);
        Span<double> window = stackalloc double[length];
        int used = 0, slot = 0;
        double extreme = 0, stop = 0, average = 0;
        bool rising = false;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            double close = bar.Close;
            if (!(close > 0) || !double.IsFinite(close) ||
                (extreme == 0 && !double.IsFinite(bar.Open)))
            {
                output[i] = double.NaN;
                extreme = 0;
                used = slot = 0;
                continue;
            }

            // The first candle selects the side. Ties start above the price.
            bool first = extreme == 0;
            bool reset = first || (rising ? close < stop : close > stop);
            if (reset) rising = first ? close > bar.Open : !rising;
            bool moved = reset || (rising ? close > extreme : close < extreme);
            if (moved)
            {
                extreme = close;
                // Compute the percentage against the decimal quote, so touching
                // the level (e.g. 93.3 at 6.7% below 100) does not flip sides.
                stop = extreme is >= 1e-10 and <= 1e24
                    ? (double)((decimal)extreme * (rising ? 1 - gap : 1 + gap))
                    : Math.FusedMultiplyAdd(rising ? -offset : offset, extreme, extreme);
            }
            if (ShowNRTR)
            {
                output[i] = stop;
                continue;
            }

            if (first) average = close;
            else
            {
                double ratio = moved ? 1 : Math.Min(1, Math.Abs(close - stop) / close / offset);
                double factor = fast * ratio * ratio;
                if (power == 3) factor *= ratio;
                average += factor * (close - average);
            }

            // At the start of each valid run, average only the available values.
            window[slot] = average;
            if (++slot == length) slot = 0;
            if (used < length) used++;
            double mean = window[0];
            for (int j = 1; j < used; j++) mean += (window[j] - mean) / (j + 1);
            output[i] = mean;
        }
        return output;
    }
}
